
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ScrapAgent.Application;
using ScrapAgent.Domain.Entities;

namespace ScrapAgent.Infrastructure;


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

