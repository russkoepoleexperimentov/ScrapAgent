using Microsoft.AspNetCore.Mvc;
using ScrapAgent.Application;

namespace ScrapAgent.Admin;

[ApiController]
[Route("admin")]
[AdminAuthorize]
public sealed class DashboardController(IAdminDashboardService dashboard) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken) =>
        Ok(await dashboard.GetDashboardAsync(cancellationToken));
}
