
using Microsoft.Extensions.DependencyInjection;
using ScrapAgent.Domain.Entities;

namespace ScrapAgent.Application;

// ============================================================
// DTOs
// ============================================================

public sealed record CreateRegistrationRequestDto(
    string RegistrationCode,
    string DeviceName,
    ClientDeviceType DeviceType,
    string? ClientIdentifier);

public sealed record RegistrationRequestResultDto(
    Guid RequestId,
    string PollingSecret,
    RegistrationRequestStatus Status,
    DateTimeOffset ExpiresAt);

public sealed record RegistrationStatusDto(
    Guid RequestId,
    RegistrationRequestStatus Status,
    DateTimeOffset ExpiresAt);

public sealed record TokenPairDto(
    string AccessToken,
    string RefreshToken,
    int ExpiresIn);

public sealed record DeviceDto(
    Guid Id,
    string Name,
    ClientDeviceType Type,
    ClientDeviceStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset? LastSeenAt);

public sealed record RegistrationCodeDto(
    Guid Id,
    string Code,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt,
    RegistrationCodeStatus Status);

public sealed record AdminDashboardDto(
    int ActiveDevicesCount,
    int PendingRequestsCount,
    int ActiveRegistrationCodesCount);

// ============================================================
// Exceptions
// ============================================================

public sealed class ApplicationException : Exception
{
    public string Code { get; }

    public ApplicationException(string code, string message)
        : base(message)
    {
        Code = code;
    }
}

// ============================================================
// Repository Interfaces
// ============================================================

public interface IClientDeviceRepository
{
    Task<ClientDevice?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ClientDevice>> GetAllAsync(
        CancellationToken cancellationToken = default);

    Task AddAsync(
        ClientDevice device,
        CancellationToken cancellationToken = default);

    Task UpdateAsync(
        ClientDevice device,
        CancellationToken cancellationToken = default);
}

public interface IRegistrationCodeRepository
{
    Task<DeviceRegistrationCode?> GetByHashAsync(
        string codeHash,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DeviceRegistrationCode>> GetAllAsync(
        CancellationToken cancellationToken = default);

    Task AddAsync(
        DeviceRegistrationCode code,
        CancellationToken cancellationToken = default);

    Task UpdateAsync(
        DeviceRegistrationCode code,
        CancellationToken cancellationToken = default);
}

public interface IRegistrationRequestRepository
{
    Task<DeviceRegistrationRequest?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DeviceRegistrationRequest>> GetAllAsync(
        CancellationToken cancellationToken = default);

    Task AddAsync(
        DeviceRegistrationRequest request,
        CancellationToken cancellationToken = default);

    Task UpdateAsync(
        DeviceRegistrationRequest request,
        CancellationToken cancellationToken = default);
}

public interface IRefreshTokenRepository
{
    Task<RefreshToken?> GetByHashAsync(
        string tokenHash,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RefreshToken>> GetActiveByDeviceIdAsync(
        Guid deviceId,
        CancellationToken cancellationToken = default);

    Task AddAsync(
        RefreshToken token,
        CancellationToken cancellationToken = default);

    Task UpdateAsync(
        RefreshToken token,
        CancellationToken cancellationToken = default);
}

public interface IAdminCredentialRepository
{
    Task<AdminCredential?> GetAsync(
        CancellationToken cancellationToken = default);

    Task UpdateAsync(
        AdminCredential credential,
        CancellationToken cancellationToken = default);
}

public interface IAdminSessionRepository
{
    Task<AdminSession?> GetByTokenHashAsync(
        string tokenHash,
        CancellationToken cancellationToken = default);

    Task AddAsync(
        AdminSession session,
        CancellationToken cancellationToken = default);

    Task UpdateAsync(
        AdminSession session,
        CancellationToken cancellationToken = default);
}

public interface ISystemConfigurationRepository
{
    Task<string?> GetValueAsync(
        string key,
        CancellationToken cancellationToken = default);

    Task SetValueAsync(
        string key,
        string value,
        CancellationToken cancellationToken = default);
}

// ============================================================
// Infrastructure Contracts
// ============================================================

public interface ITokenService
{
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

// ============================================================
// Registration Service
// ============================================================

public interface IDeviceRegistrationService
{
    Task<RegistrationCodeDto> CreateRegistrationCodeAsync(
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RegistrationCodeDto>> GetRegistrationCodesAsync(
        CancellationToken cancellationToken = default);

    Task<RegistrationRequestResultDto> CreateRegistrationRequestAsync(
        CreateRegistrationRequestDto request,
        CancellationToken cancellationToken = default);

    Task<RegistrationStatusDto> GetRegistrationStatusAsync(
        Guid requestId,
        string pollingSecret,
        CancellationToken cancellationToken = default);

    Task<TokenPairDto> ExchangeRegistrationAsync(
        Guid requestId,
        string pollingSecret,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DeviceRegistrationRequest>>
        GetRegistrationRequestsAsync(
            CancellationToken cancellationToken = default);

    Task ApproveRegistrationRequestAsync(
        Guid requestId,
        CancellationToken cancellationToken = default);

    Task RejectRegistrationRequestAsync(
        Guid requestId,
        CancellationToken cancellationToken = default);
}

// ============================================================
// Device Management Service
// ============================================================

public interface IDeviceManagementService
{
    Task<IReadOnlyList<DeviceDto>> GetDevicesAsync(
        CancellationToken cancellationToken = default);

    Task<DeviceDto?> GetDeviceAsync(
        Guid deviceId,
        CancellationToken cancellationToken = default);

    Task RevokeDeviceAsync(
        Guid deviceId,
        CancellationToken cancellationToken = default);

    Task ValidateDeviceAsync(
        Guid deviceId,
        CancellationToken cancellationToken = default);
}

// ============================================================
// Authentication Service
// ============================================================

public interface IAuthenticationService
{
    Task<TokenPairDto> RefreshAsync(
        string refreshToken,
        CancellationToken cancellationToken = default);

    Task LogoutAsync(
        Guid deviceId,
        string refreshToken,
        CancellationToken cancellationToken = default);

    Task LogoutAllAsync(
        Guid deviceId,
        CancellationToken cancellationToken = default);
}

// ============================================================
// Admin Authentication Service
// ============================================================

public interface IAdminAuthenticationService
{
    Task<bool> IsSetupCompletedAsync(
        CancellationToken cancellationToken = default);

    Task SetupAsync(
        string password,
        CancellationToken cancellationToken = default);

    Task<string?> LoginAsync(
        string password,
        CancellationToken cancellationToken = default);

    Task LogoutAsync(
        string sessionToken,
        CancellationToken cancellationToken = default);

    Task<bool> ValidateSessionAsync(
        string sessionToken,
        CancellationToken cancellationToken = default);
}

// ============================================================
// Dashboard Service
// ============================================================

public interface IAdminDashboardService
{
    Task<AdminDashboardDto> GetDashboardAsync(
        CancellationToken cancellationToken = default);
}

// ============================================================
// Application Service Implementations
// ============================================================

public sealed class DeviceRegistrationService
    : IDeviceRegistrationService
{
    public Task<RegistrationCodeDto> CreateRegistrationCodeAsync(
        CancellationToken cancellationToken = default)
        => throw new NotImplementedException();

    public Task<IReadOnlyList<RegistrationCodeDto>>
        GetRegistrationCodesAsync(
            CancellationToken cancellationToken = default)
        => throw new NotImplementedException();

    public Task<RegistrationRequestResultDto>
        CreateRegistrationRequestAsync(
            CreateRegistrationRequestDto request,
            CancellationToken cancellationToken = default)
        => throw new NotImplementedException();

    public Task<RegistrationStatusDto> GetRegistrationStatusAsync(
        Guid requestId,
        string pollingSecret,
        CancellationToken cancellationToken = default)
        => throw new NotImplementedException();

    public Task<TokenPairDto> ExchangeRegistrationAsync(
        Guid requestId,
        string pollingSecret,
        CancellationToken cancellationToken = default)
        => throw new NotImplementedException();

    public Task<IReadOnlyList<DeviceRegistrationRequest>>
        GetRegistrationRequestsAsync(
            CancellationToken cancellationToken = default)
        => throw new NotImplementedException();

    public Task ApproveRegistrationRequestAsync(
        Guid requestId,
        CancellationToken cancellationToken = default)
        => throw new NotImplementedException();

    public Task RejectRegistrationRequestAsync(
        Guid requestId,
        CancellationToken cancellationToken = default)
        => throw new NotImplementedException();
}

public sealed class DeviceManagementService
    : IDeviceManagementService
{
    public Task<IReadOnlyList<DeviceDto>> GetDevicesAsync(
        CancellationToken cancellationToken = default)
        => throw new NotImplementedException();

    public Task<DeviceDto?> GetDeviceAsync(
        Guid deviceId,
        CancellationToken cancellationToken = default)
        => throw new NotImplementedException();

    public Task RevokeDeviceAsync(
        Guid deviceId,
        CancellationToken cancellationToken = default)
        => throw new NotImplementedException();

    public Task ValidateDeviceAsync(
        Guid deviceId,
        CancellationToken cancellationToken = default)
        => throw new NotImplementedException();
}

public sealed class AuthenticationService : IAuthenticationService
{
    public Task<TokenPairDto> RefreshAsync(
        string refreshToken,
        CancellationToken cancellationToken = default)
        => throw new NotImplementedException();

    public Task LogoutAsync(
        Guid deviceId,
        string refreshToken,
        CancellationToken cancellationToken = default)
        => throw new NotImplementedException();

    public Task LogoutAllAsync(
        Guid deviceId,
        CancellationToken cancellationToken = default)
        => throw new NotImplementedException();
}

public sealed class AdminAuthenticationService
    : IAdminAuthenticationService
{
    public Task<bool> IsSetupCompletedAsync(
        CancellationToken cancellationToken = default)
        => throw new NotImplementedException();

    public Task SetupAsync(
        string password,
        CancellationToken cancellationToken = default)
        => throw new NotImplementedException();

    public Task<string?> LoginAsync(
        string password,
        CancellationToken cancellationToken = default)
        => throw new NotImplementedException();

    public Task LogoutAsync(
        string sessionToken,
        CancellationToken cancellationToken = default)
        => throw new NotImplementedException();

    public Task<bool> ValidateSessionAsync(
        string sessionToken,
        CancellationToken cancellationToken = default)
        => throw new NotImplementedException();
}

public sealed class AdminDashboardService : IAdminDashboardService
{
    public Task<AdminDashboardDto> GetDashboardAsync(
        CancellationToken cancellationToken = default)
        => throw new NotImplementedException();
}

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
