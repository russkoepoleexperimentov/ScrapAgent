using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using ScrapAgent.AgentKernel.Configuration;

namespace ScrapAgent.AgentKernel.Llm;

public sealed class LiteLlmGatewayClient(
    HttpClient httpClient,
    IOptions<AgentOptions> options) : ILlmGateway
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<LlmCompletion> CompleteAsync(
        IReadOnlyList<ChatMessage> messages,
        IReadOnlyList<ChatTool>? tools,
        CancellationToken cancellationToken = default)
    {
        var settings = options.Value;
        var baseUrl = settings.GatewayBaseUrl.TrimEnd('/') + "/";

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            new Uri(new Uri(baseUrl, UriKind.Absolute), "chat/completions"))
        {
            Content = JsonContent.Create(new ChatCompletionRequest
            {
                Model = settings.Model,
                Messages = messages,
                Tools = tools,
                ToolChoice = tools is { Count: > 0 } ? "auto" : null,
                Stream = false
            }, options: JsonOptions)
        };

        if (!string.IsNullOrWhiteSpace(settings.GatewayApiKey))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.GatewayApiKey);
        }

        using var response = await httpClient.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            var details = await response.Content.ReadAsStringAsync(cancellationToken);
            throw new HttpRequestException(
                $"LiteLLM returned {(int)response.StatusCode}: {Limit(details, 1000)}",
                null,
                response.StatusCode);
        }

        var completion = await response.Content.ReadFromJsonAsync<ChatCompletionResponse>(
            JsonOptions,
            cancellationToken);

        var message = completion?.Choices.FirstOrDefault()?.Message
            ?? throw new InvalidDataException("LiteLLM response did not contain a chat choice.");

        decimal? cost = null;
        if (response.Headers.TryGetValues("x-litellm-response-cost", out var values) &&
            decimal.TryParse(values.FirstOrDefault(), NumberStyles.Number, CultureInfo.InvariantCulture, out var parsedCost))
        {
            cost = parsedCost;
        }

        return new LlmCompletion(
            message,
            completion?.Usage?.PromptTokens ?? 0,
            completion?.Usage?.CompletionTokens ?? 0,
            cost);
    }

    private static string Limit(string value, int maximumLength) =>
        value.Length <= maximumLength ? value : value[..maximumLength];
}
