using System.Collections.Concurrent;

namespace ScrapAgent.AgentKernel.Runtime;

public enum ApprovalDecisionResult { Accepted, NotFound, AlreadyResolved }

public sealed record PendingToolApproval(
    Guid ActionId,
    string ToolName,
    string Description,
    string Arguments,
    DateTimeOffset ExpiresAt);

public sealed class ToolApprovalService
{
    private static readonly TimeSpan ApprovalLifetime = TimeSpan.FromMinutes(2);
    private readonly ConcurrentDictionary<Guid, PendingApproval> _pending = new();

    public PendingToolApproval Create(string ownerId, string toolName, string description, string arguments)
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var expired in _pending.Where(pair => pair.Value.Approval.ExpiresAt <= now).Select(pair => pair.Key))
            _pending.TryRemove(expired, out _);
        var approval = new PendingToolApproval(Guid.NewGuid(), toolName, description, arguments, now + ApprovalLifetime);
        _pending[approval.ActionId] = new PendingApproval(ownerId, approval);
        _ = RemoveAfterExpirationAsync(approval.ActionId);
        return approval;
    }

    public async Task<bool?> WaitForDecisionAsync(Guid actionId, CancellationToken cancellationToken)
    {
        if (!_pending.TryGetValue(actionId, out var pending))
            return null;

        try
        {
            return await pending.Decision.Task.WaitAsync(ApprovalLifetime, cancellationToken);
        }
        catch (TimeoutException)
        {
            return null;
        }
        finally
        {
            _pending.TryRemove(actionId, out _);
        }
    }

    public ApprovalDecisionResult Decide(Guid actionId, string ownerId, bool approved)
    {
        if (!_pending.TryGetValue(actionId, out var pending) || pending.Approval.ExpiresAt <= DateTimeOffset.UtcNow)
        {
            _pending.TryRemove(actionId, out _);
            return ApprovalDecisionResult.NotFound;
        }

        if (!string.Equals(pending.OwnerId, ownerId, StringComparison.Ordinal))
            return ApprovalDecisionResult.NotFound;

        return pending.Decision.TrySetResult(approved)
            ? ApprovalDecisionResult.Accepted
            : ApprovalDecisionResult.AlreadyResolved;
    }

    private async Task RemoveAfterExpirationAsync(Guid actionId)
    {
        await Task.Delay(ApprovalLifetime);
        _pending.TryRemove(actionId, out _);
    }

    private sealed record PendingApproval(string OwnerId, PendingToolApproval Approval)
    {
        public TaskCompletionSource<bool> Decision { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
