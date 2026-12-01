
using System.ComponentModel.DataAnnotations;
using System.Runtime.InteropServices;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;

namespace ScrapAgent.Admin;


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
