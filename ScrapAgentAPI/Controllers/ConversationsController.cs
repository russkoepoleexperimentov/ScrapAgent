using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using ScrapAgent.AgentKernel.Contracts;

namespace ScrapAgent.Api.Controllers;

[ApiController]
[Route("api/v1/conversations")]
public sealed class ConversationsController(IAgentRuntime agent) : ControllerBase
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [HttpPost("{conversationId}/messages")]
    [Produces("text/event-stream")]
    public async Task StreamMessage(
        [FromRoute] string conversationId,
        [FromBody] SendMessageRequest request,
        CancellationToken cancellationToken)
    {
        Response.StatusCode = StatusCodes.Status200OK;
        Response.ContentType = "text/event-stream; charset=utf-8";
        Response.Headers.CacheControl = "no-cache, no-transform";
        Response.Headers.Append("X-Accel-Buffering", "no");

        try
        {
            await foreach (var item in agent.SendAsync(
                               new AgentTurnRequest(conversationId, request.UserId, request.Text),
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
            // The Java CLI disconnected or cancelled this turn.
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
}
