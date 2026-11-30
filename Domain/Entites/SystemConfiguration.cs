
namespace ScrapAgent.Domain.Entities;

// ============================================================
// System Configuration
// ============================================================

public sealed class SystemConfiguration
{
    public Guid Id { get; set; }

    public string Key { get; set; } = string.Empty;

    public string Value { get; set; } = string.Empty;

    public DateTimeOffset UpdatedAt { get; set; }
}
