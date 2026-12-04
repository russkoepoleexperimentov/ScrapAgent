using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using ScrapAgent.Application;
using ScrapAgent.Domain.Entities;

namespace ScrapAgent.Api.Controllers;

[ApiController]
[Route("api/v1/auth")]
public sealed class AuthController(
    IDeviceRegistrationService registrations,
    IAuthenticationService authentication,
    ITokenService tokens,
    IDeviceManagementService devices) : ControllerBase
{
    [HttpPost("registration-requests")]
    public async Task<IActionResult> CreateRegistrationRequest([FromBody] RegisterDeviceRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var result = await registrations.CreateRegistrationRequestAsync(
                new CreateRegistrationRequestDto(request.RegistrationCode, request.DeviceName, request.DeviceType, request.ClientIdentifier), cancellationToken);
            return AcceptedAtAction(nameof(GetRegistrationStatus), new { id = result.RequestId }, result);
        }
        catch (ScrapAgent.Application.ApplicationException ex) { return MapError(ex); }
    }

    [HttpGet("registration-requests/{id:guid}")]
    public async Task<IActionResult> GetRegistrationStatus(Guid id, [FromHeader(Name = "X-Polling-Secret")] string pollingSecret, CancellationToken cancellationToken)
    {
        try { return Ok(await registrations.GetRegistrationStatusAsync(id, pollingSecret, cancellationToken)); }
        catch (ScrapAgent.Application.ApplicationException ex) { return MapError(ex); }
    }

    [HttpPost("registration-requests/{id:guid}/exchange")]
    public async Task<IActionResult> ExchangeRegistration(Guid id, [FromBody] ExchangeRegistrationRequest request, CancellationToken cancellationToken)
    {
        try { return Ok(ToResponse(await registrations.ExchangeRegistrationAsync(id, request.PollingSecret, cancellationToken))); }
        catch (ScrapAgent.Application.ApplicationException ex) { return MapError(ex); }
    }

    [HttpPost("refresh")]
    public async Task<IActionResult> Refresh([FromBody] RefreshTokenRequest request, CancellationToken cancellationToken)
    {
        try { return Ok(ToResponse(await authentication.RefreshAsync(request.RefreshToken, cancellationToken))); }
        catch (ScrapAgent.Application.ApplicationException ex) { return MapError(ex); }
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout([FromBody] LogoutRequest request, CancellationToken cancellationToken)
    {
        var deviceId = await GetAuthenticatedDeviceAsync(cancellationToken);
        if (deviceId is null) return Unauthorized(new { error = "invalid_access_token" });
        await authentication.LogoutAsync(deviceId.Value, request.RefreshToken, cancellationToken);
        return NoContent();
    }

    [HttpPost("logout-all")]
    public async Task<IActionResult> LogoutAll(CancellationToken cancellationToken)
    {
        var deviceId = await GetAuthenticatedDeviceAsync(cancellationToken);
        if (deviceId is null) return Unauthorized(new { error = "invalid_access_token" });
        await authentication.LogoutAllAsync(deviceId.Value, cancellationToken);
        return NoContent();
    }

    internal async Task<Guid?> GetAuthenticatedDeviceAsync(CancellationToken cancellationToken)
    {
        var header = Request.Headers.Authorization.ToString();
        if (!header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)) return null;
        var id = await tokens.ValidateAccessTokenAsync(header[7..].Trim(), cancellationToken);
        if (id is null) return null;
        try { await devices.ValidateDeviceAsync(id.Value, cancellationToken); return id; }
        catch (ScrapAgent.Application.ApplicationException) { return null; }
    }

    private static TokenResponse ToResponse(TokenPairDto pair) =>
        new(pair.AccessToken, pair.RefreshToken, "Bearer", pair.ExpiresIn);

    private IActionResult MapError(ScrapAgent.Application.ApplicationException error)
    {
        var status = error.Code switch
        {
            "registration_not_found" or "device_not_found" => StatusCodes.Status404NotFound,
            "invalid_polling_secret" or "invalid_registration_code" or "expired_registration_code" => StatusCodes.Status401Unauthorized,
            "registration_not_approved" or "registration_not_pending" or "registration_expired" => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status400BadRequest
        };
        return StatusCode(status, new { error = error.Code, message = error.Message });
    }
}

[ApiController]
[Route("api/v1/devices")]
public sealed class DeviceController(ITokenService tokens, IDeviceManagementService devices) : ControllerBase
{
    [HttpGet("me")]
    public async Task<IActionResult> GetCurrentDevice(CancellationToken cancellationToken)
    {
        var header = Request.Headers.Authorization.ToString();
        if (!header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            return Unauthorized(new { error = "invalid_access_token" });
        var deviceId = await tokens.ValidateAccessTokenAsync(header[7..].Trim(), cancellationToken);
        if (deviceId is null) return Unauthorized(new { error = "invalid_access_token" });
        try { await devices.ValidateDeviceAsync(deviceId.Value, cancellationToken); }
        catch (ScrapAgent.Application.ApplicationException) { return Unauthorized(new { error = "device_revoked" }); }
        var device = await devices.GetDeviceAsync(deviceId.Value, cancellationToken);
        return device is null ? NotFound() : Ok(device);
    }
}

public sealed class RegisterDeviceRequest
{
    [Required, StringLength(100, MinimumLength = 1)] public string RegistrationCode { get; init; } = string.Empty;
    [Required, StringLength(100, MinimumLength = 1)] public string DeviceName { get; init; } = string.Empty;
    [EnumDataType(typeof(ClientDeviceType))] public ClientDeviceType DeviceType { get; init; }
    [StringLength(200)] public string? ClientIdentifier { get; init; }
}

public sealed class ExchangeRegistrationRequest
{
    [Required] public string PollingSecret { get; init; } = string.Empty;
}

public sealed class RefreshTokenRequest
{
    [Required] public string RefreshToken { get; init; } = string.Empty;
}

public sealed class LogoutRequest
{
    [Required] public string RefreshToken { get; init; } = string.Empty;
}

public sealed record TokenResponse(string AccessToken, string RefreshToken, string TokenType, int ExpiresIn);
