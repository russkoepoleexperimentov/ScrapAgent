
using System.ComponentModel.DataAnnotations;
using System.Runtime.InteropServices;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;

namespace ScrapAgent.Admin;


// ============================================================
// Dashboard Controller
// ============================================================

[Route("admin")]
[AdminAuthorize]
public sealed class DashboardController : Controller
{
    [HttpGet("")]
    public IActionResult Index()
    {
        // TODO: Получить статистику через Application-сервисы.

        return View(new DashboardViewModel());
    }
}

