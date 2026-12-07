using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using ScrapAgent.AgentKernel.Configuration;
using ScrapAgent.AgentKernel.Runtime;

namespace ScrapAgent.Api.Controllers;

[ApiController]
[Route("api/v1/approvals")]
public sealed class ApprovalsController(
    DeviceAuthenticator authenticator,
    ToolApprovalService approvals,
    IOptions<AgentOptions> options) : ControllerBase
{
    [HttpPost("{actionId:guid}/decision")]
    public async Task<IActionResult> Decide(
        [FromRoute] Guid actionId,
        [FromBody] ApprovalDecisionRequest request,
        CancellationToken cancellationToken)
    {
        if (await authenticator.AuthenticateAsync(Request.Headers.Authorization.ToString(), cancellationToken) is null)
            return Unauthorized(new { error = "invalid_access_token" });

        return approvals.Decide(actionId, options.Value.OwnerId, request.Approved!.Value) switch
        {
            ApprovalDecisionResult.Accepted => NoContent(),
            ApprovalDecisionResult.AlreadyResolved => Conflict(new { error = "approval_already_resolved" }),
            _ => NotFound(new { error = "approval_not_found_or_expired" })
        };
    }
}

public sealed class ApprovalDecisionRequest
{
    [Required]
    public bool? Approved { get; init; }
}
