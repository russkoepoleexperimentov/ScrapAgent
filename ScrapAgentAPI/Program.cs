
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using System.ComponentModel.DataAnnotations;

namespace ScrapAgent.Api;

// ============================================================
// Request Contracts
// ============================================================

public sealed class RegisterDeviceRequest
{
    [Required]
    [StringLength(100, MinimumLength = 1)]
    public string RegistrationCode { get; set; } = string.Empty;

    [Required]
    [StringLength(100, MinimumLength = 1)]
    public string DeviceName { get; set; } = string.Empty;

    [Required]
    public ClientDeviceType DeviceType { get; set; }

    [StringLength(200)]
    public string? ClientIdentifier { get; set; }
}

public sealed class ExchangeRegistrationRequest
{
    [Required]
    public string PollingSecret { get; set; } = string.Empty;
}

public sealed class RefreshTokenRequest
{
    [Required]
    public string RefreshToken { get; set; } = string.Empty;
}

public sealed class LogoutRequest
{
    [Required]
    public string RefreshToken { get; set; } = string.Empty;
}

// ============================================================
// Response Contracts
// ============================================================

public sealed class RegistrationResponse
{
    public Guid RequestId { get; set; }

    public string PollingSecret { get; set; } = string.Empty;

    public RegistrationRequestStatus Status { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }
}

public sealed class RegistrationStatusResponse
{
    public Guid RequestId { get; set; }

    public RegistrationRequestStatus Status { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }
}

public sealed class TokenResponse
{
    public string AccessToken { get; set; } = string.Empty;

    public string RefreshToken { get; set; } = string.Empty;

    public string TokenType { get; set; } = "Bearer";

    public int ExpiresIn { get; set; }
}

public sealed class DeviceResponse
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public ClientDeviceType Type { get; set; }

    public ClientDeviceStatus Status { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? LastSeenAt { get; set; }
}

// ============================================================
// API Controller
// ============================================================

[ApiController]
[Route("api/v1/auth")]
public sealed class AuthController : ControllerBase
{
    // Здесь будут внедряться сервисы Application-слоя.

    [HttpPost("registration-requests")]
    public IActionResult CreateRegistrationRequest(
        [FromBody] RegisterDeviceRequest request)
    {
        throw new NotImplementedException();
    }

    [HttpGet("registration-requests/{id:guid}")]
    public IActionResult GetRegistrationStatus(
        [FromRoute] Guid id,
        [FromHeader(Name = "X-Polling-Secret")] string pollingSecret)
    {
        throw new NotImplementedException();
    }

    [HttpPost("registration-requests/{id:guid}/exchange")]
    public IActionResult ExchangeRegistration(
        [FromRoute] Guid id,
        [FromBody] ExchangeRegistrationRequest request)
    {
        throw new NotImplementedException();
    }

    [HttpPost("refresh")]
    public IActionResult Refresh(
        [FromBody] RefreshTokenRequest request)
    {
        throw new NotImplementedException();
    }

    [HttpPost("logout")]
    public IActionResult Logout(
        [FromBody] LogoutRequest request)
    {
        throw new NotImplementedException();
    }

    [HttpPost("logout-all")]
    public IActionResult LogoutAll()
    {
        throw new NotImplementedException();
    }
}

// ============================================================
// Device Controller
// ============================================================

[ApiController]
[Route("api/v1/devices")]
public sealed class DevicesController : ControllerBase
{
    [HttpGet("me")]
    public IActionResult GetCurrentDevice()
    {
        throw new NotImplementedException();
    }
}

// ============================================================
// API Dependency Injection
// ============================================================

public static class ServiceRegistration
{
    public static IServiceCollection AddApiServices(
        this IServiceCollection services)
    {
        services.AddControllers();

        return services;
    }
}

// ============================================================
// Domain Types
// ============================================================

public enum ClientDeviceType
{
    Cli = 1,
    TelegramBot = 2,
    MobileApp = 3,
    WebApp = 4,
    Other = 99
}

public enum ClientDeviceStatus
{
    Active = 1,
    Revoked = 2
}

public enum RegistrationRequestStatus
{
    Pending = 1,
    Approved = 2,
    Rejected = 3,
    Expired = 4,
    Completed = 5
}
