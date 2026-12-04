using ScrapAgent.Domain.Entities;

namespace ScrapAgent.Application;

public sealed class DeviceRegistrationService(
    IClientDeviceRepository devices,
    IRegistrationCodeRepository codes,
    IRegistrationRequestRepository requests,
    IRefreshTokenRepository refreshTokens,
    ISecretGenerator secrets,
    ISecretHasher hasher,
    ITokenService tokenService) : IDeviceRegistrationService
{
    private static readonly SemaphoreSlim RegistrationGate = new(1, 1);
    private static readonly TimeSpan CodeLifetime = TimeSpan.FromHours(24);
    private static readonly TimeSpan RequestLifetime = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan RefreshLifetime = TimeSpan.FromDays(30);

    public async Task<RegistrationCodeDto> CreateRegistrationCodeAsync(CancellationToken cancellationToken = default)
    {
        var raw = secrets.GenerateRegistrationCode();
        var now = DateTimeOffset.UtcNow;
        var code = new DeviceRegistrationCode
        {
            Id = Guid.NewGuid(), CodeHash = hasher.Hash(raw), Status = RegistrationCodeStatus.Active,
            CreatedAt = now, ExpiresAt = now.Add(CodeLifetime)
        };
        await codes.AddAsync(code, cancellationToken);
        return ToDto(code, raw);
    }

    public async Task<IReadOnlyList<RegistrationCodeDto>> GetRegistrationCodesAsync(CancellationToken cancellationToken = default)
    {
        var all = await codes.GetAllAsync(cancellationToken);
        var now = DateTimeOffset.UtcNow;
        foreach (var item in all.Where(x => x.Status == RegistrationCodeStatus.Active && x.ExpiresAt <= now))
        {
            item.Status = RegistrationCodeStatus.Expired;
            await codes.UpdateAsync(item, cancellationToken);
        }
        return all.OrderByDescending(x => x.CreatedAt)
            .Select(x => new RegistrationCodeDto(x.Id, string.Empty, x.CreatedAt, x.ExpiresAt, x.Status)).ToArray();
    }

    public async Task<RegistrationRequestResultDto> CreateRegistrationRequestAsync(CreateRegistrationRequestDto request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrWhiteSpace(request.DeviceName)) throw new ApplicationException("invalid_device_name", "Device name is required.");
        await RegistrationGate.WaitAsync(cancellationToken);
        try
        {
            var codeHash = hasher.Hash(request.RegistrationCode.Trim().ToUpperInvariant());
            var code = await codes.GetByHashAsync(codeHash, cancellationToken);
            if (code is null || code.Status != RegistrationCodeStatus.Active)
                throw new ApplicationException("invalid_registration_code", "Registration code is invalid or already used.");
            if (code.ExpiresAt <= DateTimeOffset.UtcNow)
            {
                code.Status = RegistrationCodeStatus.Expired;
                await codes.UpdateAsync(code, cancellationToken);
                throw new ApplicationException("expired_registration_code", "Registration code has expired.");
            }

            var now = DateTimeOffset.UtcNow;
            var pollingSecret = secrets.GeneratePollingSecret();
            var registration = new DeviceRegistrationRequest
            {
                Id = Guid.NewGuid(), RegistrationCodeId = code.Id,
                PollingSecretHash = hasher.Hash(pollingSecret),
                DeviceName = request.DeviceName.Trim(), DeviceType = request.DeviceType,
                ClientIdentifier = request.ClientIdentifier?.Trim(), Status = RegistrationRequestStatus.Pending,
                RequestedAt = now, ExpiresAt = now.Add(RequestLifetime)
            };
            code.Status = RegistrationCodeStatus.Consumed;
            code.ConsumedAt = now;
            await codes.UpdateAsync(code, cancellationToken);
            await requests.AddAsync(registration, cancellationToken);
            return new RegistrationRequestResultDto(registration.Id, pollingSecret, registration.Status, registration.ExpiresAt);
        }
        finally { RegistrationGate.Release(); }
    }

    public async Task<RegistrationStatusDto> GetRegistrationStatusAsync(Guid requestId, string pollingSecret, CancellationToken cancellationToken = default)
    {
        var request = await RequireRequestAsync(requestId, pollingSecret, cancellationToken);
        if (request.Status == RegistrationRequestStatus.Pending && request.ExpiresAt <= DateTimeOffset.UtcNow)
        {
            request.Status = RegistrationRequestStatus.Expired;
            await requests.UpdateAsync(request, cancellationToken);
        }
        return new RegistrationStatusDto(request.Id, request.Status, request.ExpiresAt);
    }

    public async Task<TokenPairDto> ExchangeRegistrationAsync(Guid requestId, string pollingSecret, CancellationToken cancellationToken = default)
    {
        await RegistrationGate.WaitAsync(cancellationToken);
        try
        {
            var request = await RequireRequestAsync(requestId, pollingSecret, cancellationToken);
            if (request.Status != RegistrationRequestStatus.Approved)
                throw new ApplicationException("registration_not_approved", "Registration has not been approved or has already been exchanged.");
            if (request.ExpiresAt <= DateTimeOffset.UtcNow)
            {
                request.Status = RegistrationRequestStatus.Expired;
                await requests.UpdateAsync(request, cancellationToken);
                throw new ApplicationException("registration_expired", "Registration request has expired.");
            }

            var now = DateTimeOffset.UtcNow;
            var device = new ClientDevice
            {
                Id = Guid.NewGuid(), Name = request.DeviceName, Type = request.DeviceType,
                ClientIdentifier = request.ClientIdentifier, Status = ClientDeviceStatus.Active, CreatedAt = now
            };
            var pair = await tokenService.CreateTokenPairAsync(device, cancellationToken);
            await devices.AddAsync(device, cancellationToken);
            await StoreRefreshTokenAsync(device.Id, pair.RefreshToken, now, cancellationToken);
            request.Status = RegistrationRequestStatus.Completed;
            request.CompletedAt = now;
            request.ClientDeviceId = device.Id;
            await requests.UpdateAsync(request, cancellationToken);
            return pair;
        }
        finally { RegistrationGate.Release(); }
    }

    public async Task<IReadOnlyList<DeviceRegistrationRequest>> GetRegistrationRequestsAsync(CancellationToken cancellationToken = default)
    {
        var all = await requests.GetAllAsync(cancellationToken);
        var now = DateTimeOffset.UtcNow;
        foreach (var item in all.Where(x => x.Status == RegistrationRequestStatus.Pending && x.ExpiresAt <= now))
        {
            item.Status = RegistrationRequestStatus.Expired;
            await requests.UpdateAsync(item, cancellationToken);
        }
        return all.OrderByDescending(x => x.RequestedAt).ToArray();
    }

    public async Task ApproveRegistrationRequestAsync(Guid requestId, CancellationToken cancellationToken = default)
    {
        var request = await requests.GetByIdAsync(requestId, cancellationToken)
            ?? throw new ApplicationException("registration_not_found", "Registration request was not found.");
        if (request.Status != RegistrationRequestStatus.Pending || request.ExpiresAt <= DateTimeOffset.UtcNow)
            throw new ApplicationException("registration_not_pending", "Only an unexpired pending request can be approved.");
        request.Status = RegistrationRequestStatus.Approved;
        request.ApprovedAt = DateTimeOffset.UtcNow;
        await requests.UpdateAsync(request, cancellationToken);
    }

    public async Task RejectRegistrationRequestAsync(Guid requestId, CancellationToken cancellationToken = default)
    {
        var request = await requests.GetByIdAsync(requestId, cancellationToken)
            ?? throw new ApplicationException("registration_not_found", "Registration request was not found.");
        if (request.Status != RegistrationRequestStatus.Pending)
            throw new ApplicationException("registration_not_pending", "Only a pending request can be rejected.");
        request.Status = RegistrationRequestStatus.Rejected;
        request.RejectedAt = DateTimeOffset.UtcNow;
        await requests.UpdateAsync(request, cancellationToken);
    }

    private async Task<DeviceRegistrationRequest> RequireRequestAsync(Guid id, string secret, CancellationToken cancellationToken)
    {
        var request = await requests.GetByIdAsync(id, cancellationToken)
            ?? throw new ApplicationException("registration_not_found", "Registration request was not found.");
        if (!hasher.Verify(secret, request.PollingSecretHash))
            throw new ApplicationException("invalid_polling_secret", "Polling secret is invalid.");
        return request;
    }

    private async Task StoreRefreshTokenAsync(Guid deviceId, string rawToken, DateTimeOffset now, CancellationToken cancellationToken) =>
        await refreshTokens.AddAsync(new RefreshToken
        {
            Id = Guid.NewGuid(), ClientDeviceId = deviceId, TokenHash = hasher.Hash(rawToken),
            Status = RefreshTokenStatus.Active, CreatedAt = now, ExpiresAt = now.Add(RefreshLifetime)
        }, cancellationToken);

    private static RegistrationCodeDto ToDto(DeviceRegistrationCode code, string raw) =>
        new(code.Id, raw, code.CreatedAt, code.ExpiresAt, code.Status);
}

public sealed class DeviceManagementService(
    IClientDeviceRepository devices,
    IRefreshTokenRepository refreshTokens) : IDeviceManagementService
{
    public async Task<IReadOnlyList<DeviceDto>> GetDevicesAsync(CancellationToken cancellationToken = default) =>
        (await devices.GetAllAsync(cancellationToken)).OrderByDescending(x => x.CreatedAt).Select(ToDto).ToArray();

    public async Task<DeviceDto?> GetDeviceAsync(Guid deviceId, CancellationToken cancellationToken = default)
    {
        var device = await devices.GetByIdAsync(deviceId, cancellationToken);
        return device is null ? null : ToDto(device);
    }

    public async Task RevokeDeviceAsync(Guid deviceId, CancellationToken cancellationToken = default)
    {
        var device = await devices.GetByIdAsync(deviceId, cancellationToken)
            ?? throw new ApplicationException("device_not_found", "Device was not found.");
        device.Status = ClientDeviceStatus.Revoked;
        device.RevokedAt = DateTimeOffset.UtcNow;
        await devices.UpdateAsync(device, cancellationToken);
        foreach (var token in await refreshTokens.GetActiveByDeviceIdAsync(deviceId, cancellationToken))
        {
            token.Status = RefreshTokenStatus.Revoked;
            token.RevokedAt = DateTimeOffset.UtcNow;
            await refreshTokens.UpdateAsync(token, cancellationToken);
        }
    }

    public async Task ValidateDeviceAsync(Guid deviceId, CancellationToken cancellationToken = default)
    {
        var device = await devices.GetByIdAsync(deviceId, cancellationToken);
        if (device is null || device.Status != ClientDeviceStatus.Active)
            throw new ApplicationException("device_revoked", "This device is not active.");
        device.LastSeenAt = DateTimeOffset.UtcNow;
        await devices.UpdateAsync(device, cancellationToken);
    }

    private static DeviceDto ToDto(ClientDevice device) =>
        new(device.Id, device.Name, device.Type, device.Status, device.CreatedAt, device.LastSeenAt);
}

public sealed class AuthenticationService(
    IClientDeviceRepository devices,
    IRefreshTokenRepository refreshTokens,
    ISecretHasher hasher,
    ITokenService tokenService) : IAuthenticationService
{
    private static readonly SemaphoreSlim RotationGate = new(1, 1);
    private static readonly TimeSpan RefreshLifetime = TimeSpan.FromDays(30);

    public async Task<TokenPairDto> RefreshAsync(string refreshToken, CancellationToken cancellationToken = default)
    {
        await RotationGate.WaitAsync(cancellationToken);
        try
        {
            var record = await refreshTokens.GetByHashAsync(hasher.Hash(refreshToken), cancellationToken);
            if (record is null || record.Status != RefreshTokenStatus.Active || record.ExpiresAt <= DateTimeOffset.UtcNow)
                throw new ApplicationException("invalid_refresh_token", "Refresh token is invalid or expired.");
            var device = await devices.GetByIdAsync(record.ClientDeviceId, cancellationToken);
            if (device is null || device.Status != ClientDeviceStatus.Active)
                throw new ApplicationException("device_revoked", "This device is not active.");

            var pair = await tokenService.CreateTokenPairAsync(device, cancellationToken);
            var now = DateTimeOffset.UtcNow;
            var replacement = new RefreshToken
            {
                Id = Guid.NewGuid(), ClientDeviceId = device.Id, TokenHash = hasher.Hash(pair.RefreshToken),
                Status = RefreshTokenStatus.Active, CreatedAt = now, ExpiresAt = now.Add(RefreshLifetime)
            };
            record.Status = RefreshTokenStatus.Rotated;
            record.RevokedAt = now;
            record.ReplacedByTokenId = replacement.Id;
            await refreshTokens.UpdateAsync(record, cancellationToken);
            await refreshTokens.AddAsync(replacement, cancellationToken);
            return pair;
        }
        finally { RotationGate.Release(); }
    }

    public async Task LogoutAsync(Guid deviceId, string refreshToken, CancellationToken cancellationToken = default)
    {
        var record = await refreshTokens.GetByHashAsync(hasher.Hash(refreshToken), cancellationToken);
        if (record is null || record.ClientDeviceId != deviceId) return;
        record.Status = RefreshTokenStatus.Revoked;
        record.RevokedAt = DateTimeOffset.UtcNow;
        await refreshTokens.UpdateAsync(record, cancellationToken);
    }

    public async Task LogoutAllAsync(Guid deviceId, CancellationToken cancellationToken = default)
    {
        foreach (var token in await refreshTokens.GetActiveByDeviceIdAsync(deviceId, cancellationToken))
        {
            token.Status = RefreshTokenStatus.Revoked;
            token.RevokedAt = DateTimeOffset.UtcNow;
            await refreshTokens.UpdateAsync(token, cancellationToken);
        }
    }
}

public sealed class AdminAuthenticationService(
    IAdminCredentialRepository credentials,
    IAdminSessionRepository sessions,
    IPasswordHasher passwordHasher,
    ISecretHasher secretHasher,
    ISecretGenerator secrets) : IAdminAuthenticationService
{
    private static readonly TimeSpan SessionLifetime = TimeSpan.FromMinutes(30);

    public async Task<bool> IsSetupCompletedAsync(CancellationToken cancellationToken = default) =>
        await credentials.GetAsync(cancellationToken) is not null;

    public async Task SetupAsync(string password, CancellationToken cancellationToken = default)
    {
        if (password.Length < 12) throw new ApplicationException("weak_password", "Admin password must contain at least 12 characters.");
        if (await credentials.GetAsync(cancellationToken) is not null)
            throw new ApplicationException("admin_already_setup", "Admin account has already been configured.");
        var now = DateTimeOffset.UtcNow;
        await credentials.UpdateAsync(new AdminCredential { Id = Guid.NewGuid(), PasswordHash = passwordHasher.Hash(password), CreatedAt = now, UpdatedAt = now }, cancellationToken);
    }

    public async Task<string?> LoginAsync(string password, CancellationToken cancellationToken = default)
    {
        var credential = await credentials.GetAsync(cancellationToken);
        if (credential is null || !passwordHasher.Verify(password, credential.PasswordHash)) return null;
        var raw = secrets.GenerateAdminSessionToken();
        var now = DateTimeOffset.UtcNow;
        await sessions.AddAsync(new AdminSession
        {
            Id = Guid.NewGuid(), SessionTokenHash = secretHasher.Hash(raw), CreatedAt = now,
            LastActivityAt = now, ExpiresAt = now.Add(SessionLifetime)
        }, cancellationToken);
        return raw;
    }

    public async Task LogoutAsync(string sessionToken, CancellationToken cancellationToken = default)
    {
        var session = await sessions.GetByTokenHashAsync(secretHasher.Hash(sessionToken), cancellationToken);
        if (session is null) return;
        session.RevokedAt = DateTimeOffset.UtcNow;
        await sessions.UpdateAsync(session, cancellationToken);
    }

    public async Task<bool> ValidateSessionAsync(string sessionToken, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(sessionToken)) return false;
        var session = await sessions.GetByTokenHashAsync(secretHasher.Hash(sessionToken), cancellationToken);
        var now = DateTimeOffset.UtcNow;
        if (session is null || session.RevokedAt is not null || session.ExpiresAt <= now) return false;
        session.LastActivityAt = now;
        session.ExpiresAt = now.Add(SessionLifetime);
        await sessions.UpdateAsync(session, cancellationToken);
        return true;
    }
}

public sealed class AdminDashboardService(
    IClientDeviceRepository devices,
    IRegistrationRequestRepository requests,
    IRegistrationCodeRepository codes) : IAdminDashboardService
{
    public async Task<AdminDashboardDto> GetDashboardAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTimeOffset.UtcNow;
        var deviceList = await devices.GetAllAsync(cancellationToken);
        var requestList = await requests.GetAllAsync(cancellationToken);
        var codeList = await codes.GetAllAsync(cancellationToken);
        return new AdminDashboardDto(
            deviceList.Count(x => x.Status == ClientDeviceStatus.Active),
            requestList.Count(x => x.Status == RegistrationRequestStatus.Pending && x.ExpiresAt > now),
            codeList.Count(x => x.Status == RegistrationCodeStatus.Active && x.ExpiresAt > now));
    }
}
