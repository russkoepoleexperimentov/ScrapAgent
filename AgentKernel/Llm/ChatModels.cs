using System.Text.Json;
using System.Text.Json.Serialization;

namespace ScrapAgent.AgentKernel.Llm;

public sealed class ChatCompletionRequest
{
    [JsonPropertyName("model")] public required string Model { get; init; }
    [JsonPropertyName("messages")] public required IReadOnlyList<ChatMessage> Messages { get; init; }
    [JsonPropertyName("tools")] public IReadOnlyList<ChatTool>? Tools { get; init; }
    [JsonPropertyName("tool_choice")] public string? ToolChoice { get; init; }
    [JsonPropertyName("stream")] public bool Stream { get; init; }
}

public sealed class ChatMessage
{
    [JsonPropertyName("role")] public required string Role { get; init; }
    [JsonPropertyName("content")] public string? Content { get; init; }
    [JsonPropertyName("tool_calls")] public IReadOnlyList<ChatToolCall>? ToolCalls { get; init; }
    [JsonPropertyName("tool_call_id")] public string? ToolCallId { get; init; }
}

public sealed class ChatTool
{
    [JsonPropertyName("type")] public string Type { get; init; } = "function";
    [JsonPropertyName("function")] public required ChatFunction Function { get; init; }
}

public sealed class ChatFunction
{
    [JsonPropertyName("name")] public required string Name { get; init; }
    [JsonPropertyName("description")] public required string Description { get; init; }
    [JsonPropertyName("parameters")] public required JsonElement Parameters { get; init; }
}

public sealed class ChatToolCall
{
    [JsonPropertyName("id")] public required string Id { get; init; }
    [JsonPropertyName("type")] public string Type { get; init; } = "function";
    [JsonPropertyName("function")] public required ChatToolCallFunction Function { get; init; }
}

public sealed class ChatToolCallFunction
{
    [JsonPropertyName("name")] public required string Name { get; init; }
    [JsonPropertyName("arguments")] public string Arguments { get; init; } = "{}";
}

public sealed class ChatCompletionResponse
{
    [JsonPropertyName("choices")] public IReadOnlyList<ChatChoice> Choices { get; init; } = [];
    [JsonPropertyName("usage")] public ChatUsage? Usage { get; init; }
}

public sealed class ChatChoice
{
    [JsonPropertyName("message")] public ChatMessage Message { get; init; } = new() { Role = "assistant" };
    [JsonPropertyName("finish_reason")] public string? FinishReason { get; init; }
}

public sealed class ChatUsage
{
    [JsonPropertyName("prompt_tokens")] public int PromptTokens { get; init; }
    [JsonPropertyName("completion_tokens")] public int CompletionTokens { get; init; }
    [JsonPropertyName("total_tokens")] public int TotalTokens { get; init; }
}

public sealed record LlmCompletion(ChatMessage Message, int InputTokens, int OutputTokens, decimal? Cost);

public interface ILlmGateway
{
    Task<LlmCompletion> CompleteAsync(
        IReadOnlyList<ChatMessage> messages,
        IReadOnlyList<ChatTool>? tools,
        CancellationToken cancellationToken = default);
}
