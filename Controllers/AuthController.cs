using MedicalApi.Data;
using MedicalApi.Models;
using MedicalApi.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace MedicalApi.Controllers;

[ApiController]
[Authorize]
[Route("api/auth")]
public class AuthController(
    MedicalDbContext db,
    IPasswordHasher<Account> passwords,
    LoginAttempts attempts,
    JwtTokens tokens,
    TotpCodes totp) : ControllerBase
{
    [AllowAnonymous]
    [EnableRateLimiting("account-entry")]
    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterRequest request, CancellationToken ct)
    {
        var invalid = AccountRules.Validate(request.Login, request.Password);
        if (invalid is not null)
            return BadRequest(new { message = invalid });

        if (!Citizen.IsValidPin(request.Pin))
            return BadRequest(new { message = "ПИН должен содержать ровно 14 цифр." });

        var patient = await db.Patients.SingleOrDefaultAsync(p => p.Pin == request.Pin, ct);
        if (patient is null || patient.ActivationHash is null ||
            !(patient.ActivationExpiresAt > DateTimeOffset.UtcNow) ||
            !ActivationCode.Matches(request.ActivationCode, patient.ActivationHash))
            return BadRequest(new { message = "Проверьте ПИН и код. За новым кодом обратитесь в регистратуру." });

        var login = AccountRules.NormalizeLogin(request.Login);
        if (await db.Accounts.AnyAsync(a => a.Login == login || a.PatientId == patient.Id, ct))
            return BadRequest(new { message = "Логин занят или для этой карточки уже есть учётная запись." });

        var account = new Account { Login = login, Role = Roles.Patient, PatientId = patient.Id };
        account.PasswordHash = passwords.HashPassword(account, request.Password);
        patient.ActivationHash = null;
        patient.ActivationExpiresAt = null;
        patient.Revision = Guid.NewGuid();
        db.Accounts.Add(account);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return BadRequest(new { message = "Код уже использован или обновлён. Проверьте данные в регистратуре." });
        }
        catch (DbUpdateException ex) when (AccountRules.IsUniqueViolation(ex))
        {
            return BadRequest(new { message = "Логин занят или для этой карточки уже есть учётная запись." });
        }

        return StatusCode(StatusCodes.Status201Created, new { account.Id, account.Login, account.Role });
    }

    [AllowAnonymous]
    [EnableRateLimiting("account-entry")]
    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken ct)
    {
        var login = AccountRules.NormalizeLogin(request.Login);
        // Повторяем чтение при параллельном входе, чтобы ни одна попытка не потерялась.
        for (int retry = 0; retry < 5; retry++)
        {
            var account = await db.Accounts.SingleOrDefaultAsync(a => a.Login == login, ct);
            var now = DateTimeOffset.UtcNow;
            var passwordResult = attempts.Verify(account, request.Password);
            if (account is null || account.Disabled)
                return InvalidCredentials();
            if (account.LockedUntil > now)
                return StatusCode(StatusCodes.Status429TooManyRequests, new { message = "Вход временно заблокирован. Повторите попытку позже." });

            long? step = account.TwoFactorSecret is not null && passwordResult != PasswordVerificationResult.Failed
                ? totp.MatchStep(account.TwoFactorSecret, request.Code, now, account.LastTotpStep)
                : null;
            bool valid = passwordResult != PasswordVerificationResult.Failed &&
                (account.TwoFactorSecret is null || step.HasValue);

            if (valid)
            {
                LoginAttempts.Reset(account);
                if (step.HasValue)
                    account.LastTotpStep = step;
                if (passwordResult == PasswordVerificationResult.SuccessRehashNeeded)
                    account.PasswordHash = passwords.HashPassword(account, request.Password);
            }
            else
            {
                LoginAttempts.RecordFailure(account, now);
            }

            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateConcurrencyException)
            {
                db.ChangeTracker.Clear();
                continue;
            }

            if (!valid)
                return InvalidCredentials();

            Response.Headers.CacheControl = "no-store";
            return Ok(tokens.Issue(account, now));
        }

        return Conflict(new { message = "Одновременно выполняется несколько запросов. Повторите попытку." });
    }

    [HttpPost("2fa/setup")]
    public async Task<IActionResult> SetupTwoFactor(PasswordRequest request, CancellationToken ct)
    {
        var account = await GetAccount(ct);
        if (account is null)
            return Unauthorized();
        if (account.TwoFactorSecret is not null)
            return Conflict(new { message = "2FA уже включена." });

        var now = DateTimeOffset.UtcNow;
        if (account.LockedUntil > now)
            return StatusCode(StatusCodes.Status429TooManyRequests);

        if (attempts.Verify(account, request.Password) == PasswordVerificationResult.Failed)
        {
            LoginAttempts.RecordFailure(account, now);
            await db.SaveChangesAsync(ct);
            return InvalidCredentials();
        }

        var secret = totp.CreateSecret();
        account.PendingTwoFactorSecret = secret.ProtectedSecret;
        account.PendingTwoFactorUntil = now.AddMinutes(10);
        account.Revision = Guid.NewGuid();
        await db.SaveChangesAsync(ct);

        Response.Headers.CacheControl = "no-store";
        var label = Uri.EscapeDataString("MedicalApi:" + account.Login);
        var uri = $"otpauth://totp/{label}?secret={secret.Base32}&issuer=MedicalApi&algorithm=SHA1&digits=6&period=30";
        return Ok(new { secret = secret.Base32, otpauthUri = uri, expiresAt = account.PendingTwoFactorUntil });
    }

    [HttpPost("2fa/confirm")]
    public async Task<IActionResult> ConfirmTwoFactor(TotpRequest request, CancellationToken ct)
    {
        var account = await GetAccount(ct);
        if (account is null)
            return Unauthorized();

        var now = DateTimeOffset.UtcNow;
        if (account.LockedUntil > now)
            return StatusCode(StatusCodes.Status429TooManyRequests);
        if (account.PendingTwoFactorSecret is null || !(account.PendingTwoFactorUntil > now))
            return BadRequest(new { message = "Начните настройку 2FA и получите новый секрет." });

        var step = totp.MatchStep(account.PendingTwoFactorSecret, request.Code, now);
        if (!step.HasValue)
        {
            LoginAttempts.RecordFailure(account, now);
            await db.SaveChangesAsync(ct);
            return Unauthorized(new { message = "Неверный код из приложения." });
        }

        account.TwoFactorSecret = account.PendingTwoFactorSecret;
        account.PendingTwoFactorSecret = null;
        account.PendingTwoFactorUntil = null;
        account.LastTotpStep = step;
        account.SessionVersion = Guid.NewGuid();
        LoginAttempts.Reset(account);
        await db.SaveChangesAsync(ct);

        return Ok(new { message = "2FA включена. Войдите снова с кодом из следующего интервала." });
    }

    private Task<Account?> GetAccount(CancellationToken ct) =>
        db.Accounts.SingleOrDefaultAsync(a => a.Id == User.GetAccountId() && !a.Disabled, ct);

    private IActionResult InvalidCredentials() =>
        Unauthorized(new { message = "Неверный логин, пароль или код 2FA." });
}
