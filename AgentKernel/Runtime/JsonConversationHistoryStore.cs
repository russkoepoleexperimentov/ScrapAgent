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
    }

    private string GetPath(string userId, string conversationId)
    {
        var root = Path.IsPathRooted(options.Value.ConversationStoreDirectory)
            ? options.Value.ConversationStoreDirectory
            : Path.Combine(options.Value.WorkspaceRoot, options.Value.ConversationStoreDirectory);
        root = Path.GetFullPath(root);
        var identity = Encoding.UTF8.GetBytes($"{userId}\n{conversationId}");
        var fileName = Convert.ToHexString(SHA256.HashData(identity)) + ".json";
        return Path.Combine(root, fileName);
    }
}
