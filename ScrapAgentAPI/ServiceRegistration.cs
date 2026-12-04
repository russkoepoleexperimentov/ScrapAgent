using Microsoft.Extensions.DependencyInjection;

namespace ScrapAgent.Api;

public static class ServiceRegistration
{
    public static IServiceCollection AddApiServices(this IServiceCollection services)
    {
        services.AddControllers().AddApplicationPart(typeof(ServiceRegistration).Assembly);
        services.AddScoped<DeviceAuthenticator>();
        return services;
    }
}
