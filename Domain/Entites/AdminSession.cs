
namespace ScrapAgent.Domain.Entities;

// ============================================================
// Admin Session
// ============================================================

public sealed class AdminSession
{
    public Guid Id { get; set; }

    /// <summary>
    /// Хеш идентификатора сессии из HttpOnly cookie.
    /// </summary>
    public string SessionTokenHash { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset LastActivityAt { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }

    public DateTimeOffset? RevokedAt { get; set; }
}
