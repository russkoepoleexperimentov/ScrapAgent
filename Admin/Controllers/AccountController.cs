
using System.ComponentModel.DataAnnotations;
using System.Runtime.InteropServices;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;

namespace ScrapAgent.Admin;


// ============================================================
// Account Controller
// ============================================================

[Route("admin/account")]
public sealed class AccountController : Controller
{
    [HttpGet("login")]
    public IActionResult Login()
    {
        return View();
    }

    [HttpPost("login")]
    [ValidateAntiForgeryToken]
    public IActionResult Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        // TODO:
        // Проверить пароль через IAdminAuthenticationService.
        // Создать серверную AdminSession.
        // Установить защищённую HttpOnly cookie.

        throw new NotImplementedException();
    }

    [HttpPost("logout")]
    [AdminAuthorize]
    [ValidateAntiForgeryToken]
    public IActionResult Logout()
    {
        // TODO:
        // Отозвать серверную сессию.
        // Удалить cookie.

        throw new NotImplementedException();
    }
}

