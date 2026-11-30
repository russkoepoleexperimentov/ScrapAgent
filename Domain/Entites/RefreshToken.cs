
namespace ScrapAgent.Domain.Entities;

// ============================================================
// Refresh Token
// ============================================================

public sealed class RefreshToken
{
    public Guid Id { get; set; }

    public Guid ClientDeviceId { get; set; }

    /// <summary>
    /// Хеш refresh-токена. Открытый токен не хранится.
    /// </summary>
    public string TokenHash { get; set; } = string.Empty;

    public RefreshTokenStatus Status { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }

    public DateTimeOffset? RevokedAt { get; set; }

    /// <summary>
    /// ID нового токена, выпущенного при ротации.
    /// </summary>
    public Guid? ReplacedByTokenId { get; set; }
}
