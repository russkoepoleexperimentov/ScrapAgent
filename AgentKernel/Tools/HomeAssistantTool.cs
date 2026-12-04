using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using ScrapAgent.AgentKernel.Configuration;

namespace ScrapAgent.AgentKernel.Tools;

public sealed class HomeAssistantTool(IHttpClientFactory clients, IOptions<AgentOptions> options) : IAgentTool
{
    public string Name => "smart_home";
    public string Description => "Read Home Assistant entity states and turn lights, switches, or input_boolean entities on/off. Change a light brightness when asked. Destructive or security-sensitive domains are not supported.";
    public JsonElement Parameters => JsonDocument.Parse("""
        {"type":"object","properties":{"action":{"type":"string","enum":["list_entities","get_state","turn_on","turn_off","set_brightness"]},"entityId":{"type":"string","description":"Home Assistant entity ID, e.g. light.desk"},"brightnessPercent":{"type":"integer","minimum":1,"maximum":100}},"required":["action"],"additionalProperties":false}
        """).RootElement.Clone();

    public async Task<string> ExecuteAsync(JsonElement args, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        if (!Uri.TryCreate(settings.HomeAssistantBaseUrl, UriKind.Absolute, out var baseUri) || baseUri.Scheme is not ("http" or "https") || string.IsNullOrWhiteSpace(settings.HomeAssistantToken))
            throw new InvalidOperationException("Configure Agent:HomeAssistantBaseUrl and Agent:HomeAssistantToken to enable smart-home actions.");
        var baseText = baseUri.ToString().TrimEnd('/') + "/";
        var client = clients.CreateClient("home-assistant");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", settings.HomeAssistantToken);
        var action = args.GetProperty("action").GetString();
        if (action == "list_entities")
        {
            using var response = await client.GetAsync(new Uri(new Uri(baseText), "api/states"), cancellationToken);
            response.EnsureSuccessStatusCode();
            using var document = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
            return JsonSerializer.Serialize(document.RootElement.EnumerateArray()
                .Where(x => x.TryGetProperty("entity_id", out var entity) && IsSupported(entity.GetString()))
                .Select(x => new { entityId = x.GetProperty("entity_id").GetString(), state = x.GetProperty("state").GetString(), name = FriendlyName(x) }));
        }

        var entityId = args.TryGetProperty("entityId", out var entityValue) ? entityValue.GetString() : null;
        if (!IsSupported(entityId)) throw new ArgumentException("entityId must identify a light, switch, or input_boolean.");
        if (action == "get_state")
        {
            using var response = await client.GetAsync(new Uri(new Uri(baseText), "api/states/" + Uri.EscapeDataString(entityId!)), cancellationToken);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadAsStringAsync(cancellationToken);
        }

        var domain = entityId!.Split('.')[0];
        var service = action switch { "turn_on" => "turn_on", "turn_off" => "turn_off", "set_brightness" when domain == "light" => "turn_on", _ => null };
        if (service is null) throw new ArgumentException("Unsupported smart-home action for this entity.");
        object payload = action == "set_brightness"
            ? new { entity_id = entityId, brightness_pct = args.TryGetProperty("brightnessPercent", out var brightness) && brightness.TryGetInt32(out var percent) ? Math.Clamp(percent, 1, 100) : 50 }
            : new { entity_id = entityId };
        using var call = await client.PostAsJsonAsync(new Uri(new Uri(baseText), $"api/services/{domain}/{service}"), payload, cancellationToken);
        call.EnsureSuccessStatusCode();
        return $"Home Assistant action '{service}' completed for {entityId}.";
    }

    private static bool IsSupported(string? id) => id is not null &&
        (id.StartsWith("light.", StringComparison.Ordinal) || id.StartsWith("switch.", StringComparison.Ordinal) || id.StartsWith("input_boolean.", StringComparison.Ordinal)) &&
        id.Length <= 200 && id.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or '-');

    private static string? FriendlyName(JsonElement entity) => entity.TryGetProperty("attributes", out var attributes) && attributes.TryGetProperty("friendly_name", out var name) ? name.GetString() : null;
}
