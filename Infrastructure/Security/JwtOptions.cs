
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ScrapAgent.Application;
using ScrapAgent.Domain.Entities;

namespace ScrapAgent.Infrastructure;


// ============================================================
// Options
// ============================================================

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = "ScrapAgent";

    public string Audience { get; set; } = "ScrapAgent.Clients";

    public int AccessTokenLifetimeMinutes { get; set; } = 15;

    public string KeyDirectory { get; set; } = "data/security/jwt";
}

