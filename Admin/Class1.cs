
using System.ComponentModel.DataAnnotations;
using System.Runtime.InteropServices;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;

namespace ScrapAgent.Admin;

// ============================================================
// ViewModels
// ============================================================

public sealed class LoginViewModel
{
    [Required]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;
}

public sealed class DashboardViewModel
{
    public int ActiveDevicesCount { get; set; }
    public int PendingRequestsCount { get; set; }
    public int ActiveRegistrationCodesCount { get; set; }
}

public sealed class RegistrationCodeViewModel
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public bool IsActive { get; set; }
}

public sealed class RegistrationRequestViewModel
{
    public Guid Id { get; set; }
    public string DeviceName { get; set; } = string.Empty;
    public string DeviceType { get; set; } = string.Empty;
    public string? ClientIdentifier { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTimeOffset RequestedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
}

public sealed class DeviceViewModel
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? LastSeenAt { get; set; }
}

// ============================================================
// Admin Authorization Filter
// ============================================================

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class AdminAuthorizeAttribute : Attribute, IAuthorizationFilter
{
    public void OnAuthorization(AuthorizationFilterContext context)
    {
        var session = context.HttpContext.Session;

        if (session.GetString("AdminAuthenticated") != "true")
        {
            context.Result = new RedirectToActionResult(
                "Login",
                "Account",
                null);
        }
    }
}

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

// ============================================================
// Admin Dependency Injection
// ============================================================

public static class ServiceRegistration
{
    public static IServiceCollection AddAdminServices(
        this IServiceCollection services)
    {
        services.AddControllersWithViews();

        services.AddSession(options =>
        {
            options.IdleTimeout = TimeSpan.FromMinutes(30);
            options.Cookie.Name = "ScrapAgent.Admin.Session";
            options.Cookie.HttpOnly = true;
            options.Cookie.IsEssential = true;
            options.Cookie.SameSite =
                Microsoft.AspNetCore.Http.SameSiteMode.Strict;
            options.Cookie.SecurePolicy =
                Microsoft.AspNetCore.Http.CookieSecurePolicy.Always;
        });

        return services;
    }
}
