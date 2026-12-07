using System.Globalization;
using System.Text.Json;
using ScrapAgent.AgentKernel.Reminders;

namespace ScrapAgent.AgentKernel.Tools;

public sealed class ReminderTool(ReminderService reminders) : IAgentTool
{
    public bool RequiresApproval(JsonElement arguments) =>
        !arguments.TryGetProperty("action", out var action) || action.GetString() != "list";
    public string Name => "reminders";
    public string Description => "Create, list, or cancel personal reminders. Due reminders appear in the shared notifications queue for the Java CLI and other connected interfaces. Use an ISO-8601 dueAt value with an explicit timezone.";
    public JsonElement Parameters => JsonDocument.Parse("""
        {"type":"object","properties":{"action":{"type":"string","enum":["create","list","cancel"]},"text":{"type":"string","description":"Reminder text"},"dueAt":{"type":"string","description":"ISO-8601 date-time, for example 2026-12-20T18:00:00+07:00"},"id":{"type":"string","format":"uuid"}},"required":["action"],"additionalProperties":false}
        """).RootElement.Clone();

    public async Task<string> ExecuteAsync(JsonElement args, CancellationToken cancellationToken)
    {
        switch (args.GetProperty("action").GetString())
        {
            case "create":
                var text = args.TryGetProperty("text", out var textValue) ? textValue.GetString()?.Trim() : null;
                if (string.IsNullOrWhiteSpace(text) || text.Length > 1000) throw new ArgumentException("Reminder text must contain 1 to 1000 characters.");
                if (!args.TryGetProperty("dueAt", out var dueValue) || !DateTimeOffset.TryParse(dueValue.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var dueAt))
                    throw new ArgumentException("dueAt must be an ISO-8601 date-time with a timezone.");
                return JsonSerializer.Serialize(await reminders.CreateAsync(text, dueAt, cancellationToken));
            case "list":
                return JsonSerializer.Serialize(await reminders.ListAsync(cancellationToken));
            case "cancel":
                if (!args.TryGetProperty("id", out var idValue) || !Guid.TryParse(idValue.GetString(), out var id))
                    throw new ArgumentException("id must be a reminder UUID.");
                return await reminders.CancelAsync(id, cancellationToken) ? "Reminder cancelled." : "Reminder not found or already delivered.";
            default:
                throw new ArgumentException("Unsupported reminder action.");
        }
    }
}
