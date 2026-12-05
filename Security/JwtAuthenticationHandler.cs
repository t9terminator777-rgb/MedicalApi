using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Encodings.Web;
using MedicalApi.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace MedicalApi.Security;

public sealed class JwtAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    JwtTokens tokens,
    MedicalDbContext db) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "Bearer";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue("Authorization", out var header))
            return AuthenticateResult.NoResult();
        if (!AuthenticationHeaderValue.TryParse(header.ToString(), out var auth)
            || !auth.Scheme.Equals(SchemeName, StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrWhiteSpace(auth.Parameter))
            return AuthenticateResult.Fail("Нужен JWT в заголовке Authorization.");

        ClaimsPrincipal user;
        try
        {
            user = new JwtSecurityTokenHandler { MapInboundClaims = false }
                .ValidateToken(auth.Parameter, tokens.ValidationParameters, out _);
        }
        catch (SecurityTokenException)
        {
            return AuthenticateResult.Fail("Подпись, срок действия или параметры JWT не прошли проверку.");
        }
        catch (ArgumentException)
        {
            return AuthenticateResult.Fail("Неверный формат JWT.");
        }

        if (user.GetAccountId() is not int id || !Guid.TryParse(user.FindFirstValue("sv"), out var version))
            return AuthenticateResult.Fail("Не найден идентификатор сессии.");

        var account = await db.Accounts.AsNoTracking().Where(a => a.Id == id).Select(a => new
        {
            a.Disabled, a.SessionVersion, a.Role, a.PatientId
        }).SingleOrDefaultAsync(Context.RequestAborted);

        if (account is null || account.Disabled || account.SessionVersion != version ||
            account.Role != user.FindFirstValue("role") ||
            (account.Role == Roles.Patient && user.GetPatientId() != account.PatientId))
            return AuthenticateResult.Fail("Сессия больше не действует.");

        return AuthenticateResult.Success(new AuthenticationTicket(user, SchemeName));
    }

    protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        var result = await HandleAuthenticateOnceAsync();
        Response.Headers.WWWAuthenticate = result.Failure is null
            ? SchemeName
            : "Bearer error=\"invalid_token\"";
        await base.HandleChallengeAsync(properties);
    }
}
