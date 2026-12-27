namespace Marina.Modules.Identity.Security;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = "MarinaERP";

    public string Audience { get; set; } = "MarinaERP.Clients";

    /// <summary>Symmetric signing key; MUST be at least 32 bytes. Override outside development.</summary>
    public string SigningKey { get; set; } = string.Empty;

    public int AccessTokenMinutes { get; set; } = 15;

    public int RefreshTokenDays { get; set; } = 7;

    public int MaxFailedAttempts { get; set; } = 5;

    public int LockoutMinutes { get; set; } = 15;
}
