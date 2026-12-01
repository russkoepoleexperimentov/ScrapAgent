
using System.ComponentModel.DataAnnotations;
using System.Runtime.InteropServices;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;

namespace ScrapAgent.Admin;


// ============================================================
// Devices Controller
// ============================================================

[Route("admin/devices")]
[AdminAuthorize]
public sealed class DevicesController : Controller
{
    [HttpGet("")]
    public IActionResult Index()
    {
        // TODO: Получить список устройств.

        return View(new List<DeviceViewModel>());
    }

    [HttpPost("{id:guid}/revoke")]
    [ValidateAntiForgeryToken]
    public IActionResult Revoke(Guid id)
    {
        // TODO:
        // Отозвать устройство.
        // Отозвать все его refresh-токены.

        throw new NotImplementedException();
    }
}

