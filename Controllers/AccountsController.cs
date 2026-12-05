using System.Data;
using MedicalApi.Data;
using MedicalApi.Models;
using MedicalApi.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MedicalApi.Controllers;

[ApiController]
[Authorize(Roles = Roles.ChiefDoctor)]
[Route("api/accounts")]
public class AccountsController(MedicalDbContext db, IPasswordHasher<Account> passwords) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken ct) =>
        Ok(await db.Accounts.AsNoTracking().OrderBy(a => a.Id)
            .Select(a => new { a.Id, a.Login, a.Role, a.PatientId, a.Disabled })
            .ToListAsync(ct));

    [HttpPost("staff")]
    public async Task<IActionResult> CreateStaff(StaffRequest request, CancellationToken ct)
    {
        if (!Roles.IsStaff(request.Role))
            return BadRequest(new { message = "Укажите роль Registrar, Doctor или ChiefDoctor." });
        var invalid = AccountRules.Validate(request.Login, request.Password);
        if (invalid is not null)
            return BadRequest(new { message = invalid });

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        if (!await IsStillActiveChief(ct))
            return Forbid();

        var account = new Account { Login = AccountRules.NormalizeLogin(request.Login), Role = request.Role };
        account.PasswordHash = passwords.HashPassword(account, request.Password);
        db.Accounts.Add(account);
        try
        {
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (AccountRules.IsUniqueViolation(ex))
        {
            return BadRequest(new { message = "Этот логин уже занят." });
        }

        return StatusCode(StatusCodes.Status201Created, new { account.Id, account.Login, account.Role });
    }

    [HttpPut("{id:int}/role")]
    public async Task<IActionResult> ChangeRole(int id, RoleRequest request, CancellationToken ct)
    {
        if (!Roles.IsKnown(request.Role))
            return BadRequest(new { message = "Допустимые роли: Patient, Registrar, Doctor, ChiefDoctor." });

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        if (!await IsStillActiveChief(ct))
            return Forbid();

        var account = await db.Accounts.FindAsync([id], ct);
        if (account is null)
            return NotFound();
        if (id == User.GetAccountId() && request.Role != Roles.ChiefDoctor)
            return Conflict(new { message = "Главврач не может снять роль с себя." });
        if (account.Role != request.Role)
        {
            account.Role = request.Role;
            InvalidateSessions(account);
            await db.SaveChangesAsync(ct);
        }
        await transaction.CommitAsync(ct);
        return Ok(new { account.Id, account.Role });
    }

    [HttpPut("{id:int}/disabled")]
    public async Task<IActionResult> SetDisabled(int id, DisableAccountRequest request, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        if (!await IsStillActiveChief(ct))
            return Forbid();

        var account = await db.Accounts.FindAsync([id], ct);
        if (account is null)
            return NotFound();
        if (!Roles.IsStaff(account.Role) || id == User.GetAccountId())
            return Conflict(new { message = "Можно заблокировать учётную запись другого сотрудника." });

        if (account.Disabled != request.Disabled)
        {
            account.Disabled = request.Disabled;
            InvalidateSessions(account);
            await db.SaveChangesAsync(ct);
        }
        await transaction.CommitAsync(ct);

        return Ok(new { account.Id, account.Disabled });
    }

    private Task<bool> IsStillActiveChief(CancellationToken ct) =>
        db.Accounts.AnyAsync(a => a.Id == User.GetAccountId() && a.Role == Roles.ChiefDoctor && !a.Disabled, ct);

    private static void InvalidateSessions(Account account)
    {
        account.SessionVersion = Guid.NewGuid();
        account.Revision = Guid.NewGuid();
    }
}
