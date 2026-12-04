using Microsoft.AspNetCore.Mvc;
using ScrapAgent.Application;

namespace ScrapAgent.Admin;

[ApiController]
[Route("admin/devices")]
[AdminAuthorize]
public sealed class DevicesController(IDeviceManagementService devices) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken) => Ok(await devices.GetDevicesAsync(cancellationToken));

    [HttpPost("{id:guid}/revoke")]
    public async Task<IActionResult> Revoke(Guid id, CancellationToken cancellationToken)
    {
        try { await devices.RevokeDeviceAsync(id, cancellationToken); return NoContent(); }
        catch (ScrapAgent.Application.ApplicationException ex) { return NotFound(new { error = ex.Code, message = ex.Message }); }
    }
}
