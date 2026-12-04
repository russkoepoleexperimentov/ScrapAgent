using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using ScrapAgent.AgentKernel.Configuration;
using ScrapAgent.AgentKernel.Llm;

namespace ScrapAgent.AgentKernel.Runtime;

public sealed class JsonConversationHistoryStore(IOptions<AgentOptions> options)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly SemaphoreSlim _indexGate = new(1, 1);

    public async Task<List<ChatMessage>?> LoadAsync(
        string userId,
        string conversationId,
        CancellationToken cancellationToken)
    {
        var path = GetPath(userId, conversationId);
        if (!File.Exists(path))
            return null;

        try
        {
            await using var stream = File.OpenRead(path);
            return await JsonSerializer.DeserializeAsync<List<ChatMessage>>(stream, JsonOptions, cancellationToken);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public async Task SaveAsync(
        string userId,
        string conversationId,
        IReadOnlyList<ChatMessage> messages,
        CancellationToken cancellationToken)
    {
        var path = GetPath(userId, conversationId);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporaryPath = path + ".tmp";
        await using (var stream = new FileStream(temporaryPath, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            await JsonSerializer.SerializeAsync(stream, messages, JsonOptions, cancellationToken);
            await stream.FlushAsync(cancellationToken);
        }

        File.Move(temporaryPath, path, overwrite: true);
        await UpdateIndexAsync(userId, conversationId, messages, cancellationToken);
    }

    public async Task<IReadOnlyList<StoredConversationSummary>> ListAsync(string userId, CancellationToken cancellationToken)
    {
        await _indexGate.WaitAsync(cancellationToken);
        try
        {
            var index = await LoadIndexAsync(userId, cancellationToken);
            return index.OrderByDescending(x => x.UpdatedAt).ToArray();
        }
        finally { _indexGate.Release(); }
    }

    public async Task<List<ChatMessage>?> GetAsync(string userId, string conversationId, CancellationToken cancellationToken) =>
        await LoadAsync(userId, conversationId, cancellationToken);

    private async Task UpdateIndexAsync(string userId, string conversationId, IReadOnlyList<ChatMessage> messages, CancellationToken cancellationToken)
    {
        await _indexGate.WaitAsync(cancellationToken);
        try
        {
            var index = await LoadIndexAsync(userId, cancellationToken);
            var visible = messages.LastOrDefault(message => (message.Role is "user" or "assistant") && !string.IsNullOrWhiteSpace(message.Content));
            var preview = visible?.Content;
            if (preview?.Length > 160) preview = preview[..160];
            var summary = new StoredConversationSummary(conversationId, DateTimeOffset.UtcNow, preview);
            var existing = index.FindIndex(item => item.ConversationId == conversationId);
            if (existing >= 0) index[existing] = summary; else index.Add(summary);
            await SaveIndexAsync(userId, index, cancellationToken);
        }
        finally { _indexGate.Release(); }
    }

    private string GetPath(string userId, string conversationId)
    {
        var identity = Encoding.UTF8.GetBytes($"{userId}\n{conversationId}");
        var fileName = Convert.ToHexString(SHA256.HashData(identity)) + ".json";
        return Path.Combine(GetRoot(), fileName);
    }

    private string GetRoot()
    {
        var root = Path.IsPathRooted(options.Value.ConversationStoreDirectory)
            ? options.Value.ConversationStoreDirectory
            : Path.Combine(options.Value.WorkspaceRoot, options.Value.ConversationStoreDirectory);
        return Path.GetFullPath(root);
    }

    private string GetIndexPath(string userId) =>
        Path.Combine(GetRoot(), "index-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(userId))) + ".json");

    private async Task<List<StoredConversationSummary>> LoadIndexAsync(string userId, CancellationToken cancellationToken)
    {
        var path = GetIndexPath(userId);
        if (!File.Exists(path)) return [];
        try
        {
            await using var stream = File.OpenRead(path);
            return await JsonSerializer.DeserializeAsync<List<StoredConversationSummary>>(stream, JsonOptions, cancellationToken) ?? [];
        }
        catch (JsonException) { return []; }
    }

    private async Task SaveIndexAsync(string userId, List<StoredConversationSummary> index, CancellationToken cancellationToken)
    {
        var path = GetIndexPath(userId);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await using (var stream = new FileStream(path + ".tmp", FileMode.Create, FileAccess.Write, FileShare.None))
            await JsonSerializer.SerializeAsync(stream, index, JsonOptions, cancellationToken);
        File.Move(path + ".tmp", path, overwrite: true);
    }
}

public sealed record StoredConversationSummary(string ConversationId, DateTimeOffset UpdatedAt, string? Preview);
