using System.Text.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ScrapAgent.AgentKernel.Configuration;

namespace ScrapAgent.AgentKernel.Reminders;

public sealed record ReminderItem(Guid Id, string OwnerId, string Text, DateTimeOffset DueAt, DateTimeOffset CreatedAt, DateTimeOffset? DeliveredAt);
public sealed record ReminderNotification(Guid Id, string OwnerId, string Text, DateTimeOffset DueAt, DateTimeOffset QueuedAt, DateTimeOffset? AcknowledgedAt);

public sealed class ReminderService(IOptions<AgentOptions> options)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly SemaphoreSlim _gate = new(1, 1);

    public async Task<ReminderItem> CreateAsync(string text, DateTimeOffset dueAt, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        if (dueAt <= now || dueAt > now.AddYears(2)) throw new ArgumentException("Reminder time must be in the future and within two years.");
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var db = await LoadAsync(cancellationToken);
            var item = new ReminderItem(Guid.NewGuid(), options.Value.OwnerId, text.Trim(), dueAt.ToUniversalTime(), now, null);
            db.Reminders.Add(item);
            await SaveAsync(db, cancellationToken);
            return item;
        }
        finally { _gate.Release(); }
    }

    public async Task<IReadOnlyList<ReminderItem>> ListAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try { return (await LoadAsync(cancellationToken)).Reminders.Where(x => x.DeliveredAt is null).OrderBy(x => x.DueAt).ToArray(); }
        finally { _gate.Release(); }
    }

    public async Task<bool> CancelAsync(Guid id, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var db = await LoadAsync(cancellationToken);
            var removed = db.Reminders.RemoveAll(x => x.Id == id && x.DeliveredAt is null) > 0;
            if (removed) await SaveAsync(db, cancellationToken);
            return removed;
        }
        finally { _gate.Release(); }
    }

    public async Task DispatchDueAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var db = await LoadAsync(cancellationToken);
            var due = db.Reminders.Where(x => x.DeliveredAt is null && x.DueAt <= DateTimeOffset.UtcNow).ToArray();
            if (due.Length == 0) return;
            var now = DateTimeOffset.UtcNow;
            foreach (var reminder in due)
            {
                var index = db.Reminders.FindIndex(x => x.Id == reminder.Id);
                if (index >= 0) db.Reminders[index] = reminder with { DeliveredAt = now };
                db.Notifications.Add(new ReminderNotification(Guid.NewGuid(), reminder.OwnerId, reminder.Text, reminder.DueAt, now, null));
            }
            await SaveAsync(db, cancellationToken);
        }
        finally { _gate.Release(); }
    }

    public async Task<IReadOnlyList<ReminderNotification>> GetNotificationsAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try { return (await LoadAsync(cancellationToken)).Notifications.Where(x => x.AcknowledgedAt is null && x.OwnerId == options.Value.OwnerId).OrderBy(x => x.QueuedAt).ToArray(); }
        finally { _gate.Release(); }
    }

    public async Task<bool> AcknowledgeAsync(Guid id, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var db = await LoadAsync(cancellationToken);
            var index = db.Notifications.FindIndex(x => x.Id == id && x.OwnerId == options.Value.OwnerId);
            if (index < 0) return false;
            db.Notifications[index] = db.Notifications[index] with { AcknowledgedAt = DateTimeOffset.UtcNow };
            await SaveAsync(db, cancellationToken);
            return true;
        }
        finally { _gate.Release(); }
    }

    private string GetPath()
    {
        var path = options.Value.ReminderStorePath;
        if (!Path.IsPathRooted(path)) path = Path.Combine(options.Value.WorkspaceRoot, path);
        return Path.GetFullPath(path);
    }
    private async Task<ReminderDatabase> LoadAsync(CancellationToken cancellationToken)
    {
        var path = GetPath();
        if (!File.Exists(path)) return new ReminderDatabase();
        await using var stream = File.OpenRead(path);
        return await JsonSerializer.DeserializeAsync<ReminderDatabase>(stream, JsonOptions, cancellationToken) ?? new ReminderDatabase();
    }
    private async Task SaveAsync(ReminderDatabase db, CancellationToken cancellationToken)
    {
        var path = GetPath();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await using (var stream = new FileStream(path + ".tmp", FileMode.Create, FileAccess.Write, FileShare.None))
            await JsonSerializer.SerializeAsync(stream, db, JsonOptions, cancellationToken);
        File.Move(path + ".tmp", path, overwrite: true);
    }
    private sealed class ReminderDatabase
    {
        public ReminderDatabase() { }
        public List<ReminderItem> Reminders { get; set; } = [];
        public List<ReminderNotification> Notifications { get; set; } = [];
    }
}

public sealed class ReminderDispatcher(ReminderService reminders, ILogger<ReminderDispatcher> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(10));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try { await reminders.DispatchDueAsync(stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex) { logger.LogError(ex, "Failed to dispatch due reminders"); }
        }
    }
}
