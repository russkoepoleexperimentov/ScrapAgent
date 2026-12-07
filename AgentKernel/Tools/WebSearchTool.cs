using System.Text.Json;
using Microsoft.Extensions.Options;
using ScrapAgent.AgentKernel.Configuration;

namespace ScrapAgent.AgentKernel.Tools;

public sealed class WebSearchTool(IHttpClientFactory clients, IOptions<AgentOptions> options) : IAgentTool
{
    public bool RequiresApproval(JsonElement arguments) => false;
    public string Name => "web_search";
    public string Description => "Search the public web through the configured SearXNG metasearch service and return result titles, snippets and links.";
    public JsonElement Parameters => JsonDocument.Parse("""{"type":"object","properties":{"query":{"type":"string","description":"Search query"},"count":{"type":"integer","minimum":1,"maximum":10}},"required":["query"],"additionalProperties":false}""").RootElement.Clone();

    public async Task<string> ExecuteAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var query = arguments.GetProperty("query").GetString()?.Trim();
        if (string.IsNullOrWhiteSpace(query)) throw new ArgumentException("Search query is required.");
        if (query.Length > 500) throw new ArgumentException("Search query is too long.");
        var count = arguments.TryGetProperty("count", out var value) && value.TryGetInt32(out var parsed)
            ? Math.Clamp(parsed, 1, 10) : 5;
        var baseUri = new Uri(options.Value.SearchBaseUrl.TrimEnd('/') + "/", UriKind.Absolute);
        var uri = new Uri(baseUri, "search?q=" + Uri.EscapeDataString(query) + "&format=json");
        using var response = await clients.CreateClient("web-search").GetAsync(uri, cancellationToken);
        response.EnsureSuccessStatusCode();
        using var document = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
        if (!document.RootElement.TryGetProperty("results", out var results) || results.ValueKind != JsonValueKind.Array)
            return "Search provider returned no results.";
        var output = results.EnumerateArray().Take(count).Select(item => new
        {
            title = GetString(item, "title"),
            url = GetString(item, "url"),
            snippet = Truncate(GetString(item, "content"), 1200)
        }).Where(x => !string.IsNullOrWhiteSpace(x.url));
        return JsonSerializer.Serialize(output);
    }

    private static string GetString(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? string.Empty : string.Empty;
    private static string Truncate(string text, int length) => text.Length <= length ? text : text[..length];
}
