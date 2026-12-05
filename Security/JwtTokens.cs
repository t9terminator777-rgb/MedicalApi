using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using MedicalApi.Models;
using Microsoft.IdentityModel.Tokens;

namespace MedicalApi.Security;

public sealed class JwtTokens(IConfiguration config)
{
    private const string Issuer = "MedicalApi";
    private const string Audience = "MedicalApi.Client";
    private static readonly TimeSpan Lifetime = TimeSpan.FromHours(1);
    private readonly SymmetricSecurityKey key = ReadKey(config);

    public TokenValidationParameters ValidationParameters => new()
    {
        ValidateIssuer = true,
        ValidIssuer = Issuer,
        ValidateAudience = true,
        ValidAudience = Audience,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = key,
        RequireSignedTokens = true,
        RequireExpirationTime = true,
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
        RoleClaimType = "role",
        NameClaimType = "sub",
        ClockSkew = TimeSpan.Zero
    };

    public object Issue(Account account, DateTimeOffset now)
    {
        var claims = new List<Claim>
        {
            new("sub", account.Id.ToString()),
            new("role", account.Role),
            new("sv", account.SessionVersion.ToString()),
            new("jti", Guid.NewGuid().ToString()),
            new("iat", now.ToUnixTimeSeconds().ToString(), ClaimValueTypes.Integer64)
        };
        if (account.PatientId is int id && account.Role == Roles.Patient)
            claims.Add(new Claim("patientId", id.ToString(), ClaimValueTypes.Integer32));

        var expiry = now.Add(Lifetime);
        var token = new JwtSecurityToken(
            Issuer, Audience, claims, now.UtcDateTime, expiry.UtcDateTime,
            new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return new { token = new JwtSecurityTokenHandler().WriteToken(token), expiresAt = expiry };
    }

    private static SymmetricSecurityKey ReadKey(IConfiguration config)
    {
        var secret = config["Jwt:Key"];
        if (string.IsNullOrWhiteSpace(secret) || Encoding.UTF8.GetByteCount(secret) < 32)
            throw new InvalidOperationException("Задайте Jwt:Key случайной строкой длиной не менее 32 байт через user-secrets.");

        return new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));
    }
}
