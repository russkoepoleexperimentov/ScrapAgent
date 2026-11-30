using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace ScrapAgent.Host;

// ============================================================
// Host Configuration
// ============================================================

public sealed class HostConfiguration
{
    public const string SectionName = "Host";

    public string ApiUrl { get; set; } = "https://0.0.0.0:5000";

    public string AdminUrl { get; set; } = "https://127.0.0.1:5001";

    public bool OpenBrowserOnFirstRun { get; set; } = true;
}

// ============================================================
// Endpoint Configuration
// ============================================================

public static class EndpointConfiguration
{
    public static void Configure(
        WebApplicationBuilder builder,
        HostConfiguration options)
    {
        builder.WebHost.ConfigureKestrel(serverOptions =>
        {
            serverOptions.ListenAnyIP(5000, listenOptions =>
            {
                listenOptions.UseHttps();
            });

            serverOptions.ListenLocalhost(5001, listenOptions =>
            {
                listenOptions.UseHttps();
            });
        });
    }
}

// ============================================================
// Service Registration
// ============================================================

public static class ServiceRegistration
{
    public static IServiceCollection AddHostServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<HostConfiguration>(
            configuration.GetSection(HostConfiguration.SectionName));

        return services;
    }
}

// ============================================================
// Host Application
// ============================================================

public static class HostApplication
{
    public static WebApplication Build(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        var hostConfiguration = builder.Configuration
            .GetSection(HostConfiguration.SectionName)
            .Get<HostConfiguration>() ?? new HostConfiguration();

        EndpointConfiguration.Configure(builder, hostConfiguration);

        builder.Services.AddHostServices(builder.Configuration);

        builder.Services.AddControllersWithViews();

        return builder.Build();
    }
}