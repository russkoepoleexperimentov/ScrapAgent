
using System.IdentityModel.Tokens.Jwt;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using ScrapAgent.Application;
using ScrapAgent.Domain.Entities;

namespace ScrapAgent.Infrastructure;

// ============================================================
// Options
// ============================================================

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = "ScrapAgent";

    public string Audience { get; set; } = "ScrapAgent.Clients";

    public int AccessTokenLifetimeMinutes { get; set; } = 15;

    public string KeyDirectory { get; set; } = "data/security/jwt";
}

// ============================================================
// Secret Generator
// ============================================================

public sealed class SecretGenerator : ISecretGenerator
{
    public string GenerateRegistrationCode()
    {
        // 12 символов из криптографически случайных байтов.
        return Convert.ToHexString(
            RandomNumberGenerator.GetBytes(6));
    }

    public string GeneratePollingSecret()
    {
        return GenerateRandomSecret(32);
    }

    public string GenerateRefreshToken()
    {
        return GenerateRandomSecret(48);
    }

    public string GenerateAdminSessionToken()
    {
        return GenerateRandomSecret(32);
    }

    private static string GenerateRandomSecret(int byteCount)
    {
        return Convert.ToBase64String(
            RandomNumberGenerator.GetBytes(byteCount));
    }
}

// ============================================================
// Secret Hasher
// ============================================================

public sealed class SecretHasher : ISecretHasher
{
    public string Hash(string secret)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(secret);

        var bytes = Encoding.UTF8.GetBytes(secret);

        return Convert.ToHexString(
            SHA256.HashData(bytes));
    }

    public bool Verify(string secret, string hash)
    {
        if (string.IsNullOrWhiteSpace(secret) ||
            string.IsNullOrWhiteSpace(hash))
        {
            return false;
        }

        var actualHash = SHA256.HashData(
            Encoding.UTF8.GetBytes(secret));

        byte[] expectedHash;

        try
        {
            expectedHash = Convert.FromHexString(hash);
        }
        catch (FormatException)
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(
            actualHash,
            expectedHash);
    }
}

// ============================================================
// Password Hasher
// ============================================================

public sealed class PasswordHasher : IPasswordHasher
{
    private const int SaltSize = 16;
    private const int HashSize = 32;
    private const int Iterations = 600_000;

    public string Hash(string password)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(password);

        var salt = RandomNumberGenerator.GetBytes(SaltSize);

        var hash = Rfc2898DeriveBytes.Pbkdf2(
            password,
            salt,
            Iterations,
            HashAlgorithmName.SHA256,
            HashSize);

        return $"PBKDF2-SHA256${Iterations}$" +
               $"{Convert.ToBase64String(salt)}$" +
               $"{Convert.ToBase64String(hash)}";
    }

    public bool Verify(string password, string passwordHash)
    {
        if (string.IsNullOrWhiteSpace(password) ||
            string.IsNullOrWhiteSpace(passwordHash))
        {
            return false;
        }

        var parts = passwordHash.Split('$');

        if (parts.Length != 4 ||
            parts[0] != "PBKDF2-SHA256" ||
            !int.TryParse(parts[1], out var iterations))
        {
            return false;
        }

        if (iterations < 100_000 || iterations > 2_000_000)
            return false;

        try
        {
            var salt = Convert.FromBase64String(parts[2]);
            var expectedHash = Convert.FromBase64String(parts[3]);

            var actualHash = Rfc2898DeriveBytes.Pbkdf2(
                password,
                salt,
                iterations,
                HashAlgorithmName.SHA256,
                expectedHash.Length);

            return CryptographicOperations.FixedTimeEquals(
                actualHash,
                expectedHash);
        }
        catch (FormatException)
        {
            return false;
        }
    }
}

// ============================================================
// JWT Key Manager
// ============================================================

public sealed class JwtKeyManager : IDisposable
{
    private readonly RSA _rsa;

    public string KeyId { get; }

    public RsaSecurityKey SigningKey { get; }

    public JwtKeyManager(string keyDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(keyDirectory);

        Directory.CreateDirectory(keyDirectory);

        var privateKeyPath = Path.Combine(
            keyDirectory,
            "private.pem");

        _rsa = RSA.Create();

        if (File.Exists(privateKeyPath))
        {
            var privateKey = File.ReadAllText(privateKeyPath);

            _rsa.ImportFromPem(privateKey);
        }
        else
        {
            _rsa.KeySize = 3072;

            var privateKey = _rsa.ExportPkcs8PrivateKeyPem();

            using var file = new FileStream(
                privateKeyPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None);

            using var writer = new StreamWriter(file);

            writer.Write(privateKey);

            writer.Flush();

            file.Flush(true);
        }

        KeyId = Convert.ToHexString(
            SHA256.HashData(_rsa.ExportSubjectPublicKeyInfo()))[..16];

        SigningKey = new RsaSecurityKey(_rsa)
        {
            KeyId = KeyId
        };
    }

    public void Dispose()
    {
        _rsa.Dispose();
    }
}

// ============================================================
// JWT Signing Service
// ============================================================

public sealed class JwtSigningService : ITokenService
{
    private readonly JwtKeyManager _keyManager;
    private readonly JwtOptions _options;
    private readonly ISecretGenerator _secretGenerator;
    private readonly ISecretHasher _secretHasher;

    public JwtSigningService(
        JwtKeyManager keyManager,
        JwtOptions options,
        ISecretGenerator secretGenerator,
        ISecretHasher secretHasher)
    {
        _keyManager = keyManager;
        _options = options;
        _secretGenerator = secretGenerator;
        _secretHasher = secretHasher;
    }

    public Task<string> CreateAccessTokenAsync(
        ClientDevice device,
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;

        var credentials = new SigningCredentials(
            _keyManager.SigningKey,
            SecurityAlgorithms.RsaSha256);

        var header = new JwtHeader(credentials)
        {
            ["kid"] = _keyManager.KeyId
        };

        var payload = new JwtPayload
        {
            ["iss"] = _options.Issuer,
            ["aud"] = _options.Audience,
            ["sub"] = device.Id.ToString(),
            ["jti"] = Guid.NewGuid().ToString("N"),
            ["iat"] = new DateTimeOffset(now).ToUnixTimeSeconds(),
            ["nbf"] = new DateTimeOffset(now).ToUnixTimeSeconds(),
            ["exp"] = new DateTimeOffset(
                now.AddMinutes(_options.AccessTokenLifetimeMinutes)
            ).ToUnixTimeSeconds()
        };

        var token = new JwtSecurityToken(header, payload);

        return Task.FromResult(
            new JwtSecurityTokenHandler().WriteToken(token));
    }

    public async Task<TokenPairDto> CreateTokenPairAsync(
        ClientDevice device,
        CancellationToken cancellationToken = default)
    {
        var accessToken = await CreateAccessTokenAsync(
            device,
            cancellationToken);

        var refreshToken = _secretGenerator.GenerateRefreshToken();

        return new TokenPairDto(
            accessToken,
            refreshToken,
            _options.AccessTokenLifetimeMinutes * 60);
    }
}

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
