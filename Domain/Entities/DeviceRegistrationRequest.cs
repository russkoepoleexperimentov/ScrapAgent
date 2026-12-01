
namespace ScrapAgent.Domain.Entities;

// ============================================================
// Device Registration Request
// ============================================================

public sealed class DeviceRegistrationRequest
{
    public Guid Id { get; set; }

    public Guid RegistrationCodeId { get; set; }

    /// <summary>
    /// Хеш секрета, с помощью которого клиент
    /// проверяет статус своей заявки и получает токены.
    /// </summary>
    public string PollingSecretHash { get; set; } = string.Empty;

    public string DeviceName { get; set; } = string.Empty;

    public ClientDeviceType DeviceType { get; set; }

    public string? ClientIdentifier { get; set; }

    public RegistrationRequestStatus Status { get; set; }

    public DateTimeOffset RequestedAt { get; set; }

    /// <summary>
    /// Срок жизни заявки. Не путать со сроком
    /// действия одноразового кода регистрации.
    /// </summary>
    public DateTimeOffset ExpiresAt { get; set; }

    public DateTimeOffset? ApprovedAt { get; set; }

    public DateTimeOffset? RejectedAt { get; set; }

    public DateTimeOffset? CompletedAt { get; set; }

    /// <summary>
    /// Устройство, созданное после одобрения заявки.
    /// </summary>
    public Guid? ClientDeviceId { get; set; }
}
