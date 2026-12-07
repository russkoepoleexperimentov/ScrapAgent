using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using ScrapAgent.AgentKernel.Configuration;

namespace ScrapAgent.AgentKernel.Tools;

public sealed class GitHubTool(IHttpClientFactory clients, IOptions<AgentOptions> options) : IAgentTool
{
    public bool RequiresApproval(JsonElement arguments)
    {
        if (!arguments.TryGetProperty("action", out var action))
            return true;
        return action.GetString() is not ("search_repositories" or "get_repository" or "list_issues");
    }
    public string Name => "github";
    public string Description => "Search public repositories, inspect a repository, list issues, or create an issue when the user explicitly asks. Private repositories and writes require a configured GitHub token.";
    public JsonElement Parameters => JsonDocument.Parse("""
        {"type":"object","properties":{"action":{"type":"string","enum":["search_repositories","get_repository","list_issues","create_issue"]},"query":{"type":"string"},"owner":{"type":"string"},"repo":{"type":"string"},"state":{"type":"string","enum":["open","closed","all"]},"title":{"type":"string"},"body":{"type":"string"},"count":{"type":"integer","minimum":1,"maximum":20}},"required":["action"],"additionalProperties":false}
        """).RootElement.Clone();

    public async Task<string> ExecuteAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var action = arguments.GetProperty("action").GetString();
        var client = clients.CreateClient("github");
        var api = new Uri(options.Value.GitHubApiBaseUrl.TrimEnd('/') + "/", UriKind.Absolute);
        using var request = new HttpRequestMessage();
        switch (action)
        {
            case "search_repositories":
                var query = Required(arguments, "query");
                request.Method = HttpMethod.Get;
                request.RequestUri = new Uri(api, $"search/repositories?q={Uri.EscapeDataString(query)}&per_page={GetCount(arguments)}");
                break;
            case "get_repository":
                request.Method = HttpMethod.Get;
                request.RequestUri = new Uri(api, $"repos/{Segment(Required(arguments, "owner"))}/{Segment(Required(arguments, "repo"))}");
                break;
            case "list_issues":
                request.Method = HttpMethod.Get;
                var state = arguments.TryGetProperty("state", out var stateValue) ? stateValue.GetString() ?? "open" : "open";
                request.RequestUri = new Uri(api, $"repos/{Segment(Required(arguments, "owner"))}/{Segment(Required(arguments, "repo"))}/issues?state={state}&per_page={GetCount(arguments)}");
                break;
            case "create_issue":
                if (string.IsNullOrWhiteSpace(options.Value.GitHubToken))
                    throw new InvalidOperationException("Set Agent:GitHubToken before creating GitHub issues.");
                request.Method = HttpMethod.Post;
                request.RequestUri = new Uri(api, $"repos/{Segment(Required(arguments, "owner"))}/{Segment(Required(arguments, "repo"))}/issues");
                request.Content = new StringContent(JsonSerializer.Serialize(new
                {
                    title = Required(arguments, "title"),
                    body = arguments.TryGetProperty("body", out var bodyValue) ? bodyValue.GetString() : string.Empty
                }), Encoding.UTF8, "application/json");
                break;
            default:
                throw new ArgumentException("Unsupported GitHub action.");
        }

        if (!string.IsNullOrWhiteSpace(options.Value.GitHubToken))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.Value.GitHubToken);
        using var response = await client.SendAsync(request, cancellationToken);
        var responseText = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"GitHub API returned {(int)response.StatusCode}: {Limit(responseText, 1000)}");
        using var parsed = JsonDocument.Parse(responseText);
        return Limit(parsed.RootElement.GetRawText(), 24_000);
    }

    private static string Required(JsonElement args, string name)
    {
        var value = args.TryGetProperty(name, out var item) ? item.GetString()?.Trim() : null;
        return string.IsNullOrWhiteSpace(value) ? throw new ArgumentException($"'{name}' is required.") : value;
    }
    private static string Segment(string value) => Uri.EscapeDataString(value);
    private static int GetCount(JsonElement args) => args.TryGetProperty("count", out var value) && value.TryGetInt32(out var count) ? Math.Clamp(count, 1, 20) : 10;
    private static string Limit(string value, int maximum) => value.Length <= maximum ? value : value[..maximum];
}
