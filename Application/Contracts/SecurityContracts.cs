
using Microsoft.Extensions.DependencyInjection;
using ScrapAgent.Domain.Entities;

namespace ScrapAgent.Application;


// ============================================================
// Infrastructure Contracts
// ============================================================

public interface ITokenService
{
    Task<Guid?> ValidateAccessTokenAsync(
        string token,
        CancellationToken cancellationToken = default);

    Task<TokenPairDto> CreateTokenPairAsync(
        ClientDevice device,
        CancellationToken cancellationToken = default);

    Task<string> CreateAccessTokenAsync(
        ClientDevice device,
        CancellationToken cancellationToken = default);
}

public interface ISecretGenerator
{
    string GenerateRegistrationCode();

    string GeneratePollingSecret();

    string GenerateRefreshToken();

    string GenerateAdminSessionToken();
}

public interface IPasswordHasher
{
    string Hash(string password);

    bool Verify(string password, string passwordHash);
}

public interface ISecretHasher
{
    string Hash(string secret);

    bool Verify(string secret, string hash);
}

