namespace ScrapAgent.AgentKernel.Contracts;

public enum AgentApprovalMode { Auto, Confirm }

public sealed record AgentTurnRequest(
    string ConversationId,
    string UserId,
    string Text,
    AgentApprovalMode ApprovalMode = AgentApprovalMode.Auto);

public abstract record AgentEvent;

public sealed record AgentStatus(string Text) : AgentEvent;
public sealed record AssistantText(string Text) : AgentEvent;
public sealed record ToolStarted(string Name, string DisplayName) : AgentEvent;
public sealed record ToolCompleted(string Name, bool Success) : AgentEvent;
public sealed record ApprovalRequired(
    Guid ActionId,
    string ToolName,
    string Description,
    string Arguments,
    DateTimeOffset ExpiresAt) : AgentEvent;
public sealed record UsageReported(string Model, int InputTokens, int OutputTokens, decimal? Cost) : AgentEvent;
public sealed record TurnCompleted(string ConversationId) : AgentEvent;
public sealed record AgentFailure(string Code, string Message) : AgentEvent;

public interface IAgentRuntime
{
    IAsyncEnumerable<AgentEvent> SendAsync(
        AgentTurnRequest request,
        CancellationToken cancellationToken = default);
}
