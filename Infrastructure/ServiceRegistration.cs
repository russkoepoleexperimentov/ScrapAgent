
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ScrapAgent.Application;
using ScrapAgent.Domain.Entities;
using ScrapAgent.Infrastructure.Persistence;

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

        services.AddSingleton(provider =>
        {
            var environment = provider.GetRequiredService<Microsoft.AspNetCore.Hosting.IWebHostEnvironment>();
            var storePath = configuration["Auth:StorePath"] ?? "data/security/auth-store.json";
            if (!Path.IsPathRooted(storePath))
                storePath = Path.Combine(environment.ContentRootPath, storePath);
            return new JsonAuthRepository(Path.GetFullPath(storePath));
        });
        services.AddSingleton<IClientDeviceRepository>(provider => provider.GetRequiredService<JsonAuthRepository>());
        services.AddSingleton<IRegistrationCodeRepository>(provider => provider.GetRequiredService<JsonAuthRepository>());
        services.AddSingleton<IRegistrationRequestRepository>(provider => provider.GetRequiredService<JsonAuthRepository>());
        services.AddSingleton<IRefreshTokenRepository>(provider => provider.GetRequiredService<JsonAuthRepository>());
        services.AddSingleton<IAdminCredentialRepository>(provider => provider.GetRequiredService<JsonAuthRepository>());
        services.AddSingleton<IAdminSessionRepository>(provider => provider.GetRequiredService<JsonAuthRepository>());
        services.AddSingleton<ISystemConfigurationRepository>(provider => provider.GetRequiredService<JsonAuthRepository>());

        return services;
    }
}
