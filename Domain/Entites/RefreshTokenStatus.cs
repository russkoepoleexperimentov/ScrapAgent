
namespace ScrapAgent.Domain.Entities;

public enum RefreshTokenStatus
{
    Active = 1,
    Rotated = 2,
    Revoked = 3,
    Expired = 4
}
