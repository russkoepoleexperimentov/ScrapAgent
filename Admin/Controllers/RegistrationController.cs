using Microsoft.AspNetCore.Mvc;
using ScrapAgent.Application;

namespace ScrapAgent.Admin;

[ApiController]
[Route("admin/registration")]
[AdminAuthorize]
public sealed class RegistrationController(IDeviceRegistrationService registrations) : ControllerBase
{
    [HttpGet("codes")]
    public async Task<IActionResult> Codes(CancellationToken cancellationToken) => Ok(await registrations.GetRegistrationCodesAsync(cancellationToken));

    [HttpPost("codes/create")]
    public async Task<IActionResult> CreateCode(CancellationToken cancellationToken) =>
        Ok(await registrations.CreateRegistrationCodeAsync(cancellationToken));

    [HttpGet("requests")]
    public async Task<IActionResult> Requests(CancellationToken cancellationToken)
    {
        var requests = await registrations.GetRegistrationRequestsAsync(cancellationToken);
        return Ok(requests.Select(request => new
        {
            request.Id,
            request.DeviceName,
            request.DeviceType,
            request.ClientIdentifier,
            request.Status,
            request.RequestedAt,
            request.ExpiresAt,
            request.ApprovedAt,
            request.RejectedAt,
            request.CompletedAt,
            request.ClientDeviceId
        }));
    }

    [HttpPost("requests/{id:guid}/approve")]
    public async Task<IActionResult> Approve(Guid id, CancellationToken cancellationToken)
    {
        try { await registrations.ApproveRegistrationRequestAsync(id, cancellationToken); return NoContent(); }
        catch (ScrapAgent.Application.ApplicationException ex) { return Conflict(new { error = ex.Code, message = ex.Message }); }
    }

    [HttpPost("requests/{id:guid}/reject")]
    public async Task<IActionResult> Reject(Guid id, CancellationToken cancellationToken)
    {
        try { await registrations.RejectRegistrationRequestAsync(id, cancellationToken); return NoContent(); }
        catch (ScrapAgent.Application.ApplicationException ex) { return Conflict(new { error = ex.Code, message = ex.Message }); }
    }
}
