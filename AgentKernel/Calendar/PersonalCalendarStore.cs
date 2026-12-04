using System.Text.Json;
using Microsoft.Extensions.Options;
using ScrapAgent.AgentKernel.Configuration;

namespace ScrapAgent.AgentKernel.Calendar;

public sealed record CalendarEvent(Guid Id, string Title, string? Description, DateTimeOffset StartsAt, DateTimeOffset EndsAt, DateTimeOffset CreatedAt);

public sealed class PersonalCalendarStore(IOptions<AgentOptions> options)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly SemaphoreSlim _gate = new(1, 1);

    public async Task<IReadOnlyList<CalendarEvent>> ListAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try { return (await LoadAsync(cancellationToken)).Where(x => x.StartsAt < to && x.EndsAt >= from).OrderBy(x => x.StartsAt).ToArray(); }
        finally { _gate.Release(); }
    }

    public async Task<CalendarEvent> CreateAsync(string title, string? description, DateTimeOffset startsAt, DateTimeOffset endsAt, CancellationToken cancellationToken)
    {
        if (startsAt >= endsAt) throw new ArgumentException("Event end must be later than its start.");
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var events = await LoadAsync(cancellationToken);
            var item = new CalendarEvent(Guid.NewGuid(), title.Trim(), description?.Trim(), startsAt, endsAt, DateTimeOffset.UtcNow);
            events.Add(item);
            await SaveAsync(events, cancellationToken);
            return item;
        }
        finally { _gate.Release(); }
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var events = await LoadAsync(cancellationToken);
            var removed = events.RemoveAll(x => x.Id == id) > 0;
            if (removed) await SaveAsync(events, cancellationToken);
            return removed;
        }
        finally { _gate.Release(); }
    }

    private string GetPath()
    {
        var path = options.Value.CalendarStorePath;
        if (!Path.IsPathRooted(path)) path = Path.Combine(options.Value.WorkspaceRoot, path);
        return Path.GetFullPath(path);
    }

    private async Task<List<CalendarEvent>> LoadAsync(CancellationToken cancellationToken)
    {
        var path = GetPath();
        if (!File.Exists(path)) return [];
        await using var stream = File.OpenRead(path);
        return await JsonSerializer.DeserializeAsync<List<CalendarEvent>>(stream, JsonOptions, cancellationToken) ?? [];
    }

    private async Task SaveAsync(List<CalendarEvent> events, CancellationToken cancellationToken)
    {
        var path = GetPath();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await using (var stream = new FileStream(path + ".tmp", FileMode.Create, FileAccess.Write, FileShare.None))
            await JsonSerializer.SerializeAsync(stream, events, JsonOptions, cancellationToken);
        File.Move(path + ".tmp", path, overwrite: true);
    }
}
