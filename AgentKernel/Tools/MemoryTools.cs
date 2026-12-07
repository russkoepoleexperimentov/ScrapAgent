using System.Text.Json;
using ScrapAgent.AgentKernel.Memory;

namespace ScrapAgent.AgentKernel.Tools;

public sealed class RememberMemoryTool(IEmbeddingClient embeddings, VectorMemoryStore store) : IAgentTool
{
    public string Name => "remember_memory";
    public string Description => "Save a durable fact or preference the user explicitly wants the assistant to remember.";
    public JsonElement Parameters => JsonDocument.Parse("""
        {"type":"object","properties":{"text":{"type":"string","description":"A concise fact or preference to remember"}},"required":["text"],"additionalProperties":false}
        """).RootElement.Clone();

    public async Task<string> ExecuteAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var text = arguments.GetProperty("text").GetString() ?? string.Empty;
        var vector = await embeddings.EmbedAsync(text, cancellationToken);
        await store.RememberAsync(text, vector, cancellationToken);
        return "Saved to long-term memory.";
    }
}

public sealed class SearchMemoryTool(IEmbeddingClient embeddings, VectorMemoryStore store) : IAgentTool
{
    public bool RequiresApproval(JsonElement arguments) => false;
    public string Name => "search_memory";
    public string Description => "Search long-term memory for relevant facts, preferences, or prior decisions.";
    public JsonElement Parameters => JsonDocument.Parse("""
        {"type":"object","properties":{"query":{"type":"string","description":"What to search for"},"count":{"type":"integer","minimum":1,"maximum":10}},"required":["query"],"additionalProperties":false}
        """).RootElement.Clone();

    public async Task<string> ExecuteAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var query = arguments.GetProperty("query").GetString() ?? string.Empty;
        var count = arguments.TryGetProperty("count", out var countValue) && countValue.TryGetInt32(out var parsed)
            ? Math.Clamp(parsed, 1, 10)
            : 5;
        var queryVector = await embeddings.EmbedAsync(query, cancellationToken);
        var matches = await store.SearchAsync(queryVector, count, cancellationToken);
        return JsonSerializer.Serialize(matches.Select(match => new
        {
            match.Text,
            match.CreatedAt,
            score = Math.Round(match.Score, 4)
        }));
    }
}
