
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

