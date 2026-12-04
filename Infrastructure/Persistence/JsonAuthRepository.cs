using System.Text.Json;
using ScrapAgent.Application;
using ScrapAgent.Domain.Entities;

namespace ScrapAgent.Infrastructure.Persistence;

/// <summary>Small dependency-free persistent store for the personal assistant deployment.</summary>
public sealed class JsonAuthRepository(string filePath) :
    IClientDeviceRepository,
    IRegistrationCodeRepository,
    IRegistrationRequestRepository,
    IRefreshTokenRepository,
    IAdminCredentialRepository,
    IAdminSessionRepository,
    ISystemConfigurationRepository
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly SemaphoreSlim _gate = new(1, 1);

    Task<ClientDevice?> IClientDeviceRepository.GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        ReadAsync(db => db.Devices.FirstOrDefault(x => x.Id == id), cancellationToken);
    Task<IReadOnlyList<ClientDevice>> IClientDeviceRepository.GetAllAsync(CancellationToken cancellationToken) =>
        ReadAsync<IReadOnlyList<ClientDevice>>(db => db.Devices.ToArray(), cancellationToken);
    public Task AddAsync(ClientDevice device, CancellationToken cancellationToken = default) =>
        WriteAsync(db => db.Devices.Add(device), cancellationToken);
    public Task UpdateAsync(ClientDevice device, CancellationToken cancellationToken = default) =>
        WriteAsync(db => Replace(db.Devices, device, x => x.Id), cancellationToken);

    Task<DeviceRegistrationCode?> IRegistrationCodeRepository.GetByHashAsync(string codeHash, CancellationToken cancellationToken) =>
        ReadAsync(db => db.Codes.FirstOrDefault(x => x.CodeHash == codeHash), cancellationToken);
    Task<IReadOnlyList<DeviceRegistrationCode>> IRegistrationCodeRepository.GetAllAsync(CancellationToken cancellationToken) =>
        ReadAsync<IReadOnlyList<DeviceRegistrationCode>>(db => db.Codes.ToArray(), cancellationToken);
    public Task AddAsync(DeviceRegistrationCode code, CancellationToken cancellationToken = default) =>
        WriteAsync(db => db.Codes.Add(code), cancellationToken);
    public Task UpdateAsync(DeviceRegistrationCode code, CancellationToken cancellationToken = default) =>
        WriteAsync(db => Replace(db.Codes, code, x => x.Id), cancellationToken);

    Task<DeviceRegistrationRequest?> IRegistrationRequestRepository.GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        ReadAsync(db => db.Requests.FirstOrDefault(x => x.Id == id), cancellationToken);
    Task<IReadOnlyList<DeviceRegistrationRequest>> IRegistrationRequestRepository.GetAllAsync(CancellationToken cancellationToken) =>
        ReadAsync<IReadOnlyList<DeviceRegistrationRequest>>(db => db.Requests.ToArray(), cancellationToken);
    public Task AddAsync(DeviceRegistrationRequest request, CancellationToken cancellationToken = default) =>
        WriteAsync(db => db.Requests.Add(request), cancellationToken);
    public Task UpdateAsync(DeviceRegistrationRequest request, CancellationToken cancellationToken = default) =>
        WriteAsync(db => Replace(db.Requests, request, x => x.Id), cancellationToken);

    Task<RefreshToken?> IRefreshTokenRepository.GetByHashAsync(string tokenHash, CancellationToken cancellationToken) =>
        ReadAsync(db => db.RefreshTokens.FirstOrDefault(x => x.TokenHash == tokenHash), cancellationToken);
    public Task<IReadOnlyList<RefreshToken>> GetActiveByDeviceIdAsync(Guid deviceId, CancellationToken cancellationToken = default) =>
        ReadAsync<IReadOnlyList<RefreshToken>>(db => db.RefreshTokens.Where(x => x.ClientDeviceId == deviceId && x.Status == RefreshTokenStatus.Active).ToArray(), cancellationToken);
    public Task AddAsync(RefreshToken token, CancellationToken cancellationToken = default) =>
        WriteAsync(db => db.RefreshTokens.Add(token), cancellationToken);
    public Task UpdateAsync(RefreshToken token, CancellationToken cancellationToken = default) =>
        WriteAsync(db => Replace(db.RefreshTokens, token, x => x.Id), cancellationToken);

    public Task<AdminCredential?> GetAsync(CancellationToken cancellationToken = default) =>
        ReadAsync(db => db.AdminCredential, cancellationToken);
    public Task UpdateAsync(AdminCredential credential, CancellationToken cancellationToken = default) =>
        WriteAsync(db => db.AdminCredential = credential, cancellationToken);

    public Task<AdminSession?> GetByTokenHashAsync(string tokenHash, CancellationToken cancellationToken = default) =>
        ReadAsync(db => db.AdminSessions.FirstOrDefault(x => x.SessionTokenHash == tokenHash), cancellationToken);
    public Task AddAsync(AdminSession session, CancellationToken cancellationToken = default) =>
        WriteAsync(db => db.AdminSessions.Add(session), cancellationToken);
    public Task UpdateAsync(AdminSession session, CancellationToken cancellationToken = default) =>
        WriteAsync(db => Replace(db.AdminSessions, session, x => x.Id), cancellationToken);

    public Task<string?> GetValueAsync(string key, CancellationToken cancellationToken = default) =>
        ReadAsync(db => db.Configuration.GetValueOrDefault(key), cancellationToken);
    public Task SetValueAsync(string key, string value, CancellationToken cancellationToken = default) =>
        WriteAsync(db => db.Configuration[key] = value, cancellationToken);

    private async Task<T> ReadAsync<T>(Func<AuthDatabase, T> operation, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try { return operation(await LoadAsync(cancellationToken)); }
        finally { _gate.Release(); }
    }

    private async Task WriteAsync(Action<AuthDatabase> operation, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var database = await LoadAsync(cancellationToken);
            operation(database);
            Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
            var temp = filePath + ".tmp";
            await using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
                await JsonSerializer.SerializeAsync(stream, database, JsonOptions, cancellationToken);
            File.Move(temp, filePath, overwrite: true);
        }
        finally { _gate.Release(); }
    }

    private async Task<AuthDatabase> LoadAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(filePath)) return new AuthDatabase();
        await using var stream = File.OpenRead(filePath);
        return await JsonSerializer.DeserializeAsync<AuthDatabase>(stream, JsonOptions, cancellationToken) ?? new AuthDatabase();
    }

    private static void Replace<T>(List<T> list, T item, Func<T, Guid> id)
    {
        var index = list.FindIndex(existing => id(existing) == id(item));
        if (index < 0) list.Add(item); else list[index] = item;
    }

    private sealed class AuthDatabase
    {
        public AuthDatabase() { }
        public List<ClientDevice> Devices { get; set; } = [];
        public List<DeviceRegistrationCode> Codes { get; set; } = [];
        public List<DeviceRegistrationRequest> Requests { get; set; } = [];
        public List<RefreshToken> RefreshTokens { get; set; } = [];
        public AdminCredential? AdminCredential { get; set; }
        public List<AdminSession> AdminSessions { get; set; } = [];
        public Dictionary<string, string> Configuration { get; set; } = new(StringComparer.Ordinal);
    }
}
