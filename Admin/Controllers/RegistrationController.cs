
using System.ComponentModel.DataAnnotations;
using System.Runtime.InteropServices;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;

namespace ScrapAgent.Admin;


// ============================================================
// Registration Controller
// ============================================================

[Route("admin/registration")]
[AdminAuthorize]
public sealed class RegistrationController : Controller
{
    [HttpGet("codes")]
    public IActionResult Codes()
    {
        // TODO: Получить список кодов регистрации.

        return View(new List<RegistrationCodeViewModel>());
    }

    [HttpPost("codes/create")]
    [ValidateAntiForgeryToken]
    public IActionResult CreateCode()
    {
        // TODO: Создать одноразовый код регистрации.
        // Открытый код показать администратору только один раз.

        throw new NotImplementedException();
    }

    [HttpGet("requests")]
    public IActionResult Requests()
    {
        // TODO: Получить список заявок.

        return View(new List<RegistrationRequestViewModel>());
    }

    [HttpPost("requests/{id:guid}/approve")]
    [ValidateAntiForgeryToken]
    public IActionResult Approve(Guid id)
    {
        // TODO: Одобрить заявку и создать ClientDevice.

        throw new NotImplementedException();
    }

    [HttpPost("requests/{id:guid}/reject")]
    [ValidateAntiForgeryToken]
    public IActionResult Reject(Guid id)
    {
        // TODO: Отклонить заявку.

        throw new NotImplementedException();
    }
}

