
using Microsoft.Extensions.DependencyInjection;
using ScrapAgent.Domain.Entities;

namespace ScrapAgent.Application;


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

