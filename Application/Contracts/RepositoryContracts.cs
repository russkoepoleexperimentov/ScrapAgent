
using Microsoft.Extensions.DependencyInjection;
using ScrapAgent.Domain.Entities;

namespace ScrapAgent.Application;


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

