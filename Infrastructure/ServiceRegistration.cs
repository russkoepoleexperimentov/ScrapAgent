
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ScrapAgent.Application;
using ScrapAgent.Domain.Entities;

namespace ScrapAgent.Infrastructure;


// ============================================================
// Dependency Injection
// ============================================================

public static class ServiceRegistration
{
    public static IServiceCollection AddInfrastructureServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var jwtOptions = configuration
            .GetSection(JwtOptions.SectionName)
            .Get<JwtOptions>() ?? new JwtOptions();

        services.AddSingleton(jwtOptions);

        services.AddSingleton(provider =>
        {
            var environment = provider
                .GetRequiredService<Microsoft.AspNetCore.Hosting.IWebHostEnvironment>();

            var keyDirectory = Path.IsPathRooted(jwtOptions.KeyDirectory)
                ? jwtOptions.KeyDirectory
                : Path.Combine(
                    environment.ContentRootPath,
                    jwtOptions.KeyDirectory);

            return new JwtKeyManager(keyDirectory);
        });

        services.AddSingleton<ISecretGenerator, SecretGenerator>();
        services.AddSingleton<ISecretHasher, SecretHasher>();
        services.AddSingleton<IPasswordHasher, PasswordHasher>();

        services.AddSingleton<ITokenService, JwtSigningService>();

        return services;
    }
}
