using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using ScrapAgent.AgentKernel.Configuration;

namespace ScrapAgent.AgentKernel.Memory;

public interface IEmbeddingClient
{
    Task<float[]> EmbedAsync(string text, CancellationToken cancellationToken);
}

public sealed class LiteLlmEmbeddingClient(
    HttpClient httpClient,
    IOptions<AgentOptions> options) : IEmbeddingClient
{
    public async Task<float[]> EmbedAsync(string text, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var baseUrl = settings.GatewayBaseUrl.TrimEnd('/') + "/";
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            new Uri(new Uri(baseUrl, UriKind.Absolute), "embeddings"))
        {
            Content = JsonContent.Create(new EmbeddingRequest(settings.EmbeddingModel, text))
        };

        if (!string.IsNullOrWhiteSpace(settings.GatewayApiKey))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.GatewayApiKey);

        using var response = await httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<EmbeddingResponse>(cancellationToken);
        return result?.Data.FirstOrDefault()?.Embedding
            ?? throw new InvalidDataException("LiteLLM embedding response did not contain a vector.");
    }

    private sealed record EmbeddingRequest(
        [property: JsonPropertyName("model")] string Model,
        [property: JsonPropertyName("input")] string Input);

    private sealed class EmbeddingResponse
    {
        [JsonPropertyName("data")] public IReadOnlyList<EmbeddingData> Data { get; init; } = [];
    }

    private sealed class EmbeddingData
    {
        [JsonPropertyName("embedding")] public float[]? Embedding { get; init; }
    }
}
