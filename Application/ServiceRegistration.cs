
using Microsoft.Extensions.DependencyInjection;
using ScrapAgent.Domain.Entities;

namespace ScrapAgent.Application;


// ============================================================
// Dependency Injection
// ============================================================

public static class ServiceRegistration
{
    public static IServiceCollection AddApplicationServices(
        this IServiceCollection services)
    {
        services.AddScoped<IDeviceRegistrationService,
            DeviceRegistrationService>();

        services.AddScoped<IDeviceManagementService,
            DeviceManagementService>();

        services.AddScoped<IAuthenticationService,
            AuthenticationService>();

        services.AddScoped<IAdminAuthenticationService,
            AdminAuthenticationService>();

        services.AddScoped<IAdminDashboardService,
            AdminDashboardService>();

        return services;
    }
}
