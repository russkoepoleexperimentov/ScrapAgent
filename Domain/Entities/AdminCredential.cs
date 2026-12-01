
namespace ScrapAgent.Domain.Entities;

// ============================================================
// Admin Credential
// ============================================================

public sealed class AdminCredential
{
    public Guid Id { get; set; }

    /// <summary>
    /// Хеш пароля администратора.
    /// Пароль в открытом виде не хранится.
    /// </summary>
    public string PasswordHash { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
