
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

    public Task<Guid?> ValidateAccessTokenAsync(
        string token,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            var parts = token.Split('.');
            if (parts.Length != 3) return Task.FromResult<Guid?>(null);
            using var header = JsonDocument.Parse(Base64UrlDecode(parts[0]));
            using var payload = JsonDocument.Parse(Base64UrlDecode(parts[1]));
            var root = payload.RootElement;
            var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            if (header.RootElement.GetProperty("alg").GetString() != "RS256" ||
                (header.RootElement.TryGetProperty("kid", out var kid) && kid.GetString() != _keyManager.KeyId) ||
                root.GetProperty("iss").GetString() != _options.Issuer ||
                root.GetProperty("aud").GetString() != _options.Audience ||
                root.GetProperty("exp").GetInt64() <= now ||
                (root.TryGetProperty("nbf", out var notBefore) && notBefore.GetInt64() > now + 30) ||
                !_keyManager.SigningKey.VerifyData(
                    Encoding.ASCII.GetBytes($"{parts[0]}.{parts[1]}"),
                    Base64UrlDecode(parts[2]),
                    HashAlgorithmName.SHA256,
                    RSASignaturePadding.Pkcs1))
                return Task.FromResult<Guid?>(null);

            return Task.FromResult<Guid?>(Guid.TryParse(root.GetProperty("sub").GetString(), out var id) ? id : null);
        }
        catch (Exception ex) when (ex is FormatException or JsonException or InvalidOperationException or KeyNotFoundException or CryptographicException)
        {
            return Task.FromResult<Guid?>(null);
        }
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

    private static byte[] Base64UrlDecode(string value)
    {
        var normalized = value.Replace('-', '+').Replace('_', '/');
        normalized += (normalized.Length % 4) switch { 2 => "==", 3 => "=", 0 => "", _ => throw new FormatException() };
        return Convert.FromBase64String(normalized);
    }
}

