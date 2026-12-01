
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ScrapAgent.Application;
using ScrapAgent.Domain.Entities;

namespace ScrapAgent.Infrastructure;


// ============================================================
// JWT Key Manager
// ============================================================

public sealed class JwtKeyManager : IDisposable
{
    private readonly RSA _rsa;

    public string KeyId { get; }

    public RSA SigningKey => _rsa;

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
        var now = DateTimeOffset.UtcNow;
        var header = new Dictionary<string, object>
        {
            ["alg"] = "RS256",
            ["typ"] = "JWT",
            ["kid"] = _keyManager.KeyId
        };
        var payload = new Dictionary<string, object>
        {
            ["iss"] = _options.Issuer,
            ["aud"] = _options.Audience,
            ["sub"] = device.Id.ToString(),
            ["jti"] = Guid.NewGuid().ToString("N"),
            ["iat"] = now.ToUnixTimeSeconds(),
            ["nbf"] = now.ToUnixTimeSeconds(),
            ["exp"] = now.AddMinutes(_options.AccessTokenLifetimeMinutes).ToUnixTimeSeconds()
        };

        var encodedHeader = Base64UrlEncode(JsonSerializer.SerializeToUtf8Bytes(header));
        var encodedPayload = Base64UrlEncode(JsonSerializer.SerializeToUtf8Bytes(payload));
        var unsignedToken = $"{encodedHeader}.{encodedPayload}";
        var signature = _keyManager.SigningKey.SignData(
            Encoding.ASCII.GetBytes(unsignedToken),
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1);

        return Task.FromResult($"{unsignedToken}.{Base64UrlEncode(signature)}");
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

    private static string Base64UrlEncode(byte[] data) =>
        Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}

