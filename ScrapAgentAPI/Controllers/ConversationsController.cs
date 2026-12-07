using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using ScrapAgent.Api;
using ScrapAgent.AgentKernel.Contracts;
using ScrapAgent.AgentKernel.Configuration;
using ScrapAgent.AgentKernel.Runtime;

namespace ScrapAgent.Api.Controllers;

[ApiController]
[Route("api/v1/conversations")]
public sealed class ConversationsController(
    IAgentRuntime agent,
    DeviceAuthenticator authenticator,
    IOptions<AgentOptions> options,
    JsonConversationHistoryStore historyStore) : ControllerBase
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [HttpGet]
    public async Task<IActionResult> ListConversations(CancellationToken cancellationToken)
    {
        if (await authenticator.AuthenticateAsync(Request.Headers.Authorization.ToString(), cancellationToken) is null)
            return Unauthorized(new { error = "invalid_access_token" });
        return Ok(await historyStore.ListAsync(options.Value.OwnerId, cancellationToken));
    }

    [HttpGet("{conversationId}")]
    public async Task<IActionResult> GetConversation([FromRoute] string conversationId, CancellationToken cancellationToken)
    {
        if (await authenticator.AuthenticateAsync(Request.Headers.Authorization.ToString(), cancellationToken) is null)
            return Unauthorized(new { error = "invalid_access_token" });
        var history = await historyStore.GetAsync(options.Value.OwnerId, conversationId, cancellationToken);
        if (history is null) return NotFound(new { error = "conversation_not_found" });
        var messages = history
            .Where(item => (item.Role is "user" or "assistant") && !string.IsNullOrWhiteSpace(item.Content))
            .Select(item => new ConversationMessageResponse(item.Role, item.Content!));
        return Ok(new ConversationHistoryResponse(conversationId, messages));
    }

    [HttpPost("{conversationId}/messages")]
    [Produces("text/event-stream")]
    public async Task StreamMessage(
        [FromRoute] string conversationId,
        [FromBody] SendMessageRequest request,
        CancellationToken cancellationToken)
    {
        var deviceId = await authenticator.AuthenticateAsync(Request.Headers.Authorization.ToString(), cancellationToken);
        if (deviceId is null)
        {
            Response.StatusCode = StatusCodes.Status401Unauthorized;
            await Response.WriteAsJsonAsync(new { error = "invalid_access_token" }, cancellationToken);
            return;
        }

        var approvalMode = request.ApprovalMode?.ToLowerInvariant() switch
        {
            null or "auto" => AgentApprovalMode.Auto,
            "confirm" => AgentApprovalMode.Confirm,
            _ => (AgentApprovalMode?)null
        };
        if (approvalMode is null)
        {
            Response.StatusCode = StatusCodes.Status400BadRequest;
            await Response.WriteAsJsonAsync(new { error = "invalid_approval_mode", allowed = new[] { "auto", "confirm" } }, cancellationToken);
            return;
        }

        Response.StatusCode = StatusCodes.Status200OK;
        Response.ContentType = "text/event-stream; charset=utf-8";
        Response.Headers.CacheControl = "no-cache, no-transform";
        Response.Headers.Append("X-Accel-Buffering", "no");

        try
        {
            await foreach (var item in agent.SendAsync(
                               new AgentTurnRequest(conversationId, options.Value.OwnerId, request.Text, approvalMode.Value),
                               cancellationToken))
            {
                var eventName = GetEventName(item);
                var payload = JsonSerializer.Serialize(item, item.GetType(), JsonOptions);
                await Response.WriteAsync($"event: {eventName}\ndata: {payload}\n\n", cancellationToken);
                await Response.Body.FlushAsync(cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception)
        {
            if (!cancellationToken.IsCancellationRequested)
            {
                var payload = JsonSerializer.Serialize(
                    new AgentFailure("server_error", "The agent service failed while processing the request."),
                    JsonOptions);
                await Response.WriteAsync($"event: error\ndata: {payload}\n\n", CancellationToken.None);
                await Response.Body.FlushAsync(CancellationToken.None);
            }
        }
    }

    private static string GetEventName(AgentEvent item) => item switch
    {
        AgentStatus => "status",
        AssistantText => "message.delta",
        ToolStarted => "tool.started",
        ToolCompleted => "tool.completed",
        ApprovalRequired => "approval.required",
        UsageReported => "usage",
        TurnCompleted => "turn.completed",
        AgentFailure => "error",
        _ => "agent.event"
    };
}

public sealed class SendMessageRequest
{
    public string UserId { get; init; } = string.Empty;
    public string Text { get; init; } = string.Empty;
    public string? ApprovalMode { get; init; } = "auto";
}

public sealed record ConversationMessageResponse(string Role, string Text);
public sealed record ConversationHistoryResponse(string ConversationId, IEnumerable<ConversationMessageResponse> Messages);
