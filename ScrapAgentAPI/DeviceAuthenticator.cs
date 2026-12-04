using ScrapAgent.Application;

namespace ScrapAgent.Api;

public sealed class DeviceAuthenticator(ITokenService tokens, IDeviceManagementService devices)
{
    public async Task<Guid?> AuthenticateAsync(string? authorizationHeader, CancellationToken cancellationToken)
    {
        if (authorizationHeader is null || !authorizationHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)) return null;
        var id = await tokens.ValidateAccessTokenAsync(authorizationHeader[7..].Trim(), cancellationToken);
        if (id is null) return null;
        try
        {
            await devices.ValidateDeviceAsync(id.Value, cancellationToken);
            return id;
        }
        catch (ScrapAgent.Application.ApplicationException) { return null; }
    }
}
