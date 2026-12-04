using Microsoft.AspNetCore.Mvc;
using ScrapAgent.Api;
using ScrapAgent.AgentKernel.Reminders;

namespace ScrapAgent.Api.Controllers;

[ApiController]
[Route("api/v1/notifications")]
public sealed class NotificationsController(ReminderService reminders, DeviceAuthenticator authenticator) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetPending(CancellationToken cancellationToken)
    {
        if (await authenticator.AuthenticateAsync(Request.Headers.Authorization.ToString(), cancellationToken) is null)
            return Unauthorized(new { error = "invalid_access_token" });
        return Ok(await reminders.GetNotificationsAsync(cancellationToken));
    }

    [HttpPost("{id:guid}/ack")]
    public async Task<IActionResult> Acknowledge(Guid id, CancellationToken cancellationToken)
    {
        if (await authenticator.AuthenticateAsync(Request.Headers.Authorization.ToString(), cancellationToken) is null)
            return Unauthorized(new { error = "invalid_access_token" });
        return await reminders.AcknowledgeAsync(id, cancellationToken) ? NoContent() : NotFound();
    }
}
