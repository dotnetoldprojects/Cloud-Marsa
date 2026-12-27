using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Marina.Application.Abstractions;
using Marina.SharedKernel;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Marina.Modules.Identity.Security;

internal sealed record AccessTokenSubject(
    int UserId,
    string UserName,
    string FullNameAr,
    IReadOnlyList<string> Roles,
    IReadOnlyList<string> Permissions,
    bool MustChangePassword,
    int TokenVersion);

internal sealed record IssuedAccessToken(string Token, DateTime ExpiresAtUtc);

internal sealed class JwtTokenService(
    IOptions<JwtOptions> options,
    ITenantContext tenantContext,
    IClock clock)
{
    private readonly JwtOptions _options = options.Value;
    private readonly JwtSecurityTokenHandler _handler = new();

    public IssuedAccessToken CreateAccessToken(AccessTokenSubject subject)
    {
        if (!tenantContext.IsResolved)
        {
            throw new InvalidOperationException("Tenant context must be resolved before issuing an access token.");
        }

        var now = clock.UtcNow;
        var expires = now.AddMinutes(_options.AccessTokenMinutes);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, subject.UserId.ToString(CultureInfo.InvariantCulture)),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
            new("name", subject.FullNameAr),
            new("preferred_username", subject.UserName),
            new("tid", tenantContext.Code),
            new("ver", subject.TokenVersion.ToString(CultureInfo.InvariantCulture)),
            new("mcp", subject.MustChangePassword ? "1" : "0")
        };

        claims.AddRange(subject.Roles.Select(role => new Claim("role", role)));
        claims.AddRange(subject.Permissions.Select(permission => new Claim("perm", permission)));

        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.SigningKey)),
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _options.Issuer,
            audience: _options.Audience,
            claims: claims,
            notBefore: now,
            expires: expires,
            signingCredentials: credentials);

        return new IssuedAccessToken(_handler.WriteToken(token), expires);
    }
}
