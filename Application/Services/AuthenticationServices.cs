
using Microsoft.Extensions.DependencyInjection;
using ScrapAgent.Domain.Entities;

namespace ScrapAgent.Application;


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

