using System.Text.Json;
using Microsoft.Extensions.Options;
using ScrapAgent.AgentKernel.Configuration;

namespace ScrapAgent.AgentKernel.Tools;

public sealed class MarketplaceSearchTool(IHttpClientFactory clients, IOptions<AgentOptions> options) : IAgentTool
{
    public bool RequiresApproval(JsonElement arguments) => false;
    private static readonly (string Name, string Domain)[] Marketplaces =
    [
        ("Ozon", "ozon.ru"), ("Wildberries", "wildberries.ru"), ("Yandex Market", "market.yandex.ru")
    ];

    public string Name => "compare_marketplaces";
    public string Description => "Search Ozon, Wildberries, and Yandex Market for products and return links/snippets. Prices and stock must be verified on the linked marketplace because search snippets can be stale.";
    public JsonElement Parameters => JsonDocument.Parse("""
        {"type":"object","properties":{"product":{"type":"string","description":"Product name, model, and important requirements"}},"required":["product"],"additionalProperties":false}
        """).RootElement.Clone();

    public async Task<string> ExecuteAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var product = arguments.GetProperty("product").GetString()?.Trim();
        if (string.IsNullOrWhiteSpace(product) || product.Length > 300) throw new ArgumentException("Product query must contain 1 to 300 characters.");
        var baseUri = new Uri(options.Value.SearchBaseUrl.TrimEnd('/') + "/", UriKind.Absolute);
        using var client = clients.CreateClient("web-search");
        var results = new List<object>();
        foreach (var marketplace in Marketplaces)
        {
            var query = Uri.EscapeDataString($"site:{marketplace.Domain} {product}");
            using var response = await client.GetAsync(new Uri(baseUri, $"search?q={query}&format=json"), cancellationToken);
            response.EnsureSuccessStatusCode();
            using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
            if (!json.RootElement.TryGetProperty("results", out var items) || items.ValueKind != JsonValueKind.Array) continue;
            foreach (var item in items.EnumerateArray().Take(3))
            {
                var url = Read(item, "url");
                if (string.IsNullOrWhiteSpace(url)) continue;
                results.Add(new { marketplace = marketplace.Name, title = Read(item, "title"), url, snippet = Read(item, "content") });
            }
        }
        return JsonSerializer.Serialize(results);
    }

    private static string Read(JsonElement item, string name) => item.TryGetProperty(name, out var value) ? value.GetString() ?? string.Empty : string.Empty;
}
