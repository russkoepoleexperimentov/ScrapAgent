namespace ScrapAgent.AgentKernel.Contracts;

public sealed record AgentTurnRequest(string ConversationId, string UserId, string Text);

public abstract record AgentEvent;

public sealed record AgentStatus(string Text) : AgentEvent;
public sealed record AssistantText(string Text) : AgentEvent;
public sealed record ToolStarted(string Name, string DisplayName) : AgentEvent;
public sealed record ToolCompleted(string Name, bool Success) : AgentEvent;
public sealed record ApprovalRequired(string ActionId, string Description) : AgentEvent;
public sealed record UsageReported(string Model, int InputTokens, int OutputTokens, decimal? Cost) : AgentEvent;
public sealed record TurnCompleted(string ConversationId) : AgentEvent;
public sealed record AgentFailure(string Code, string Message) : AgentEvent;

public interface IAgentRuntime
{
    IAsyncEnumerable<AgentEvent> SendAsync(
        AgentTurnRequest request,
        CancellationToken cancellationToken = default);
}
