
namespace ScrapAgent.Domain.Entities;

// ============================================================
// Client Device
// ============================================================

public sealed class ClientDevice
{
    public Guid Id { get; set; }

    /// <summary>
    /// Отображаемое имя устройства.
    /// Например: "Home PC", "Telegram Bot".
    /// </summary>
    public string Name { get; set; } = string.Empty;

    public ClientDeviceType Type { get; set; }

    /// <summary>
    /// Идентификатор, предоставленный клиентом.
    /// Не является секретом или средством аутентификации.
    /// </summary>
    public string? ClientIdentifier { get; set; }

    public ClientDeviceStatus Status { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? LastSeenAt { get; set; }

    public DateTimeOffset? RevokedAt { get; set; }
}
