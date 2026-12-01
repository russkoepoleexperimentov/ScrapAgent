
namespace ScrapAgent.Domain.Entities;

// ============================================================
// Device Registration Code
// ============================================================

public sealed class DeviceRegistrationCode
{
    public Guid Id { get; set; }

    /// <summary>
    /// Хеш одноразового кода регистрации.
    /// Сам код в базе данных не хранится.
    /// </summary>
    public string CodeHash { get; set; } = string.Empty;

    public RegistrationCodeStatus Status { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }

    public DateTimeOffset? ConsumedAt { get; set; }

    public DateTimeOffset? RevokedAt { get; set; }
}
