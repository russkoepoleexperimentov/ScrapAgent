using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using Microsoft.Extensions.Options;
using ScrapAgent.AgentKernel.Calendar;
using ScrapAgent.AgentKernel.Configuration;

namespace ScrapAgent.AgentKernel.Tools;

public sealed class PersonalCalendarTool(PersonalCalendarStore calendar) : IAgentTool
{
    public bool RequiresApproval(JsonElement arguments) =>
        !arguments.TryGetProperty("action", out var action) || action.GetString() != "list";
    public string Name => "personal_calendar";
    public string Description => "Create, list, or delete events in the assistant's persistent personal calendar. Use ISO-8601 date-times with timezone offsets.";
    public JsonElement Parameters => JsonDocument.Parse("""
        {"type":"object","properties":{"action":{"type":"string","enum":["list","create","delete"]},"from":{"type":"string","description":"ISO-8601 start of range, optional for list"},"to":{"type":"string","description":"ISO-8601 end of range, optional for list"},"title":{"type":"string"},"description":{"type":"string"},"startsAt":{"type":"string"},"endsAt":{"type":"string"},"id":{"type":"string","format":"uuid"}},"required":["action"],"additionalProperties":false}
        """).RootElement.Clone();

    public async Task<string> ExecuteAsync(JsonElement args, CancellationToken cancellationToken)
    {
        var action = args.GetProperty("action").GetString();
        switch (action)
        {
            case "list":
                var now = DateTimeOffset.UtcNow;
                var from = ReadDate(args, "from", now.AddDays(-1));
                var to = ReadDate(args, "to", now.AddDays(30));
                return JsonSerializer.Serialize(await calendar.ListAsync(from, to, cancellationToken));
            case "create":
                var title = Required(args, "title");
                if (title.Length > 200) throw new ArgumentException("Event title is too long.");
                var description = args.TryGetProperty("description", out var descriptionValue) ? descriptionValue.GetString() : null;
                if (description?.Length > 4000) throw new ArgumentException("Event description is too long.");
                var created = await calendar.CreateAsync(title, description, ReadDate(args, "startsAt", null), ReadDate(args, "endsAt", null), cancellationToken);
                return JsonSerializer.Serialize(created);
            case "delete":
                if (!Guid.TryParse(Required(args, "id"), out var id)) throw new ArgumentException("Event id must be a UUID.");
                return await calendar.DeleteAsync(id, cancellationToken) ? "Event deleted." : "Event was not found.";
            default:
                throw new ArgumentException("Unsupported calendar action.");
        }
    }

    private static DateTimeOffset ReadDate(JsonElement args, string name, DateTimeOffset? fallback)
    {
        if (!args.TryGetProperty(name, out var value) || string.IsNullOrWhiteSpace(value.GetString()))
        {
            if (fallback is { } date) return date;
            throw new ArgumentException($"'{name}' must be an ISO-8601 date-time.");
        }
        if (!DateTimeOffset.TryParse(value.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed))
            throw new ArgumentException($"'{name}' must be an ISO-8601 date-time.");
        return parsed;
    }
    private static string Required(JsonElement args, string name) =>
        args.TryGetProperty(name, out var item) && !string.IsNullOrWhiteSpace(item.GetString())
            ? item.GetString()!.Trim() : throw new ArgumentException($"'{name}' is required.");
}

public sealed class ExternalCalendarTool(IHttpClientFactory clients, IOptions<AgentOptions> options) : IAgentTool
{
    public bool RequiresApproval(JsonElement arguments) => false;
    public string Name => "read_external_calendar";
    public string Description => "Read upcoming events from the configured external calendar ICS/iCalendar URL. The URL is configured by the owner and cannot be changed by the model.";
    public JsonElement Parameters => JsonDocument.Parse("""
        {"type":"object","properties":{"from":{"type":"string","description":"ISO-8601 lower bound; defaults to now"},"to":{"type":"string","description":"ISO-8601 upper bound; defaults to 30 days from now"},"count":{"type":"integer","minimum":1,"maximum":50}},"additionalProperties":false}
        """).RootElement.Clone();

    public async Task<string> ExecuteAsync(JsonElement args, CancellationToken cancellationToken)
    {
        var url = options.Value.ExternalCalendarIcsUrl;
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme is not ("https" or "http"))
            throw new InvalidOperationException("Configure Agent:ExternalCalendarIcsUrl with the calendar's private ICS URL.");
        using var response = await clients.CreateClient("external-calendar").GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength > 4_000_000) throw new InvalidOperationException("Calendar feed exceeds the 4 MB limit.");
        var ics = await response.Content.ReadAsStringAsync(cancellationToken);
        if (ics.Length > 4_000_000) throw new InvalidOperationException("Calendar feed exceeds the 4 MB limit.");
        var now = DateTimeOffset.UtcNow;
        var from = ReadDate(args, "from", now);
        var to = ReadDate(args, "to", now.AddDays(30));
        var count = args.TryGetProperty("count", out var countValue) && countValue.TryGetInt32(out var parsed) ? Math.Clamp(parsed, 1, 50) : 20;
        return JsonSerializer.Serialize(IcsParser.Parse(ics).Where(x => x.EndsAt >= from && x.StartsAt <= to).OrderBy(x => x.StartsAt).Take(count));
    }

    private static DateTimeOffset ReadDate(JsonElement args, string name, DateTimeOffset fallback) =>
        args.TryGetProperty(name, out var item) && DateTimeOffset.TryParse(item.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date) ? date : fallback;
}

internal static class IcsParser
{
    public static IReadOnlyList<CalendarEvent> Parse(string input)
    {
        var unfolded = new List<string>();
        foreach (var line in input.Replace("\r\n", "\n").Split('\n'))
        {
            if (line.StartsWith(' ') || line.StartsWith('\t'))
            {
                if (unfolded.Count > 0) unfolded[^1] += line[1..];
            }
            else unfolded.Add(line);
        }

        var result = new List<CalendarEvent>();
        Dictionary<string, string>? current = null;
        foreach (var line in unfolded)
        {
            if (line == "BEGIN:VEVENT") { current = new(StringComparer.OrdinalIgnoreCase); continue; }
            if (line == "END:VEVENT" && current is not null)
            {
                if (TryGetDate(current, "DTSTART", out var start) && TryGetDate(current, "DTEND", out var end) && start < end)
                {
                    current.TryGetValue("SUMMARY", out var title);
                    current.TryGetValue("DESCRIPTION", out var description);
                    current.TryGetValue("UID", out var uid);
                    result.Add(new CalendarEvent(GuidFrom(uid), Unescape(title ?? "(untitled)"), Unescape(description ?? string.Empty), start, end, DateTimeOffset.MinValue));
                }
                current = null;
                continue;
            }
            if (current is null) continue;
            var separator = line.IndexOf(':');
            if (separator <= 0) continue;
            var property = line[..separator].Split(';');
            var key = property[0];
            if (key is "DTSTART" or "DTEND" or "SUMMARY" or "DESCRIPTION" or "UID")
            {
                current[key] = line[(separator + 1)..];
                var timezone = property.FirstOrDefault(part => part.StartsWith("TZID=", StringComparison.OrdinalIgnoreCase));
                if (timezone is not null) current[key + "_TZID"] = timezone[5..].Trim('"');
            }
        }
        return result;
    }

    private static bool TryGetDate(Dictionary<string, string> values, string key, out DateTimeOffset parsed)
    {
        parsed = default;
        if (!values.TryGetValue(key, out var raw)) return false;
        var utcFormat = raw.EndsWith('Z');
        var formats = utcFormat
            ? new[] { "yyyyMMdd'T'HHmmss'Z'" }
            : new[] { "yyyyMMdd'T'HHmmss", "yyyyMMdd" };
        var styles = utcFormat ? DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal : DateTimeStyles.None;
        if (!DateTime.TryParseExact(raw, formats, CultureInfo.InvariantCulture, styles, out var date)) return false;
        if (values.TryGetValue(key + "_TZID", out var timezoneId))
        {
            try
            {
                var zone = TimeZoneInfo.FindSystemTimeZoneById(timezoneId);
                var utc = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(date, DateTimeKind.Unspecified), zone);
                parsed = new DateTimeOffset(utc);
                return true;
            }
            catch (TimeZoneNotFoundException) { return false; }
            catch (InvalidTimeZoneException) { return false; }
        }
        parsed = new DateTimeOffset(DateTime.SpecifyKind(date, DateTimeKind.Utc));
        return true;
    }
    private static Guid GuidFrom(string? uid) => Guid.TryParse(uid, out var id) ? id : Guid.NewGuid();
    private static string Unescape(string text) => text.Replace("\\n", "\n").Replace("\\,", ",").Replace("\\;", ";").Replace("\\\\", "\\");
}
