using System.Security.Cryptography;
using MedicalApi.Data;
using MedicalApi.Models;
using MedicalApi.Security;
using MedicalApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MedicalApi.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public class PatientsController(MedicalDbContext db, IGosReestr gosReestr) : ControllerBase
{
    [Authorize(Roles = Roles.Staff)]
    [HttpGet]
    public async Task<ActionResult<IEnumerable<Patient>>> GetAll(CancellationToken ct) =>
        Ok(await db.Patients.AsNoTracking().OrderBy(p => p.Id).ToListAsync(ct));

    [Authorize(Roles = Roles.All)]
    [HttpGet("{id:int}")]
    public async Task<ActionResult<Patient>> GetById(int id, CancellationToken ct)
    {
        if (!User.CanReadPatient(id))
            return Forbid();

        var patient = await db.Patients.FindAsync([id], ct);
        return patient is null ? NotFound() : Ok(patient);
    }

    [Authorize(Roles = Roles.PatientAndClinical)]
    [HttpGet("{id:int}/spravki")]
    public async Task<ActionResult<IEnumerable<Spravka>>> GetPatientSpravki(int id, CancellationToken ct)
    {
        if (!User.CanReadPatient(id))
            return Forbid();
        if (!await db.Patients.AnyAsync(p => p.Id == id, ct))
            return NotFound();

        return Ok(await db.Spravki.AsNoTracking().Where(s => s.PatientId == id).OrderBy(s => s.Id).ToListAsync(ct));
    }

    [Authorize(Roles = Roles.Reception)]
    [HttpPost]
    public async Task<ActionResult<Patient>> Create(CreatePatientRequest request, CancellationToken ct)
    {
        if (!Citizen.IsValidPin(request.Pin))
            return BadRequest(new { message = "ПИН должен содержать ровно 14 цифр." });

        Citizen? citizen;
        try
        {
            citizen = await gosReestr.FindAsync(request.Pin!, ct);
        }
        catch (GosReestrUnavailableException)
        {
            return StatusCode(503, new { message = "Госреестр временно недоступен. Попробуйте позже." });
        }

        if (citizen is null)
            return BadRequest(new { message = "ПИН не найден в госреестре." });

        var patient = new Patient
        {
            Pin = citizen.Pin,
            Name = citizen.Name,
            BirthDate = citizen.BirthDate.ToDateTime(TimeOnly.MinValue),
            Phone = request.Phone,
            Email = request.Email,
            BloodType = request.BloodType,
            Revision = Guid.NewGuid()
        };

        db.Patients.Add(patient);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (AccountRules.IsUniqueViolation(ex))
        {
            return Conflict(new { message = "Карточка с таким ПИН уже есть." });
        }

        return CreatedAtAction(nameof(GetById), new { id = patient.Id }, patient);
    }

    [Authorize(Roles = Roles.Reception)]
    [HttpPut("{id:int}")]
    public async Task<ActionResult<Patient>> Update(int id, PatientRequest input, CancellationToken ct)
    {
        if (InvalidBirthDate(input.BirthDate))
            return BadRequest(new { message = "Укажите дату рождения, которая уже наступила." });
        var patient = await db.Patients.FindAsync([id], ct);
        if (patient is null)
            return NotFound();

        CopyCard(input, patient);
        await db.SaveChangesAsync(ct);
        return Ok(patient);
    }

    [Authorize(Roles = Roles.ChiefDoctor)]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var patient = await db.Patients.FindAsync([id], ct);
        if (patient is null)
            return NotFound();

        db.Patients.Remove(patient);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [Authorize(Roles = Roles.Reception)]
    [HttpPost("{id:int}/activation-code")]
    public async Task<IActionResult> IssueActivationCode(int id, CancellationToken ct)
    {
        var patient = await db.Patients.FindAsync([id], ct);
        if (patient is null)
            return NotFound();
        if (patient.Pin is null || await db.Accounts.AnyAsync(a => a.PatientId == id, ct))
            return Conflict(new { message = "Для выдачи кода нужна карточка с ПИН без учётной записи." });

        var code = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        patient.ActivationHash = ActivationCode.Hash(code);
        patient.ActivationExpiresAt = DateTimeOffset.UtcNow.AddMinutes(15);
        patient.Revision = Guid.NewGuid();
        await db.SaveChangesAsync(ct);

        Response.Headers.CacheControl = "no-store";
        return Ok(new { activationCode = code, expiresAt = patient.ActivationExpiresAt });
    }

    private static bool InvalidBirthDate(DateTime value) =>
        value == default || value.Date > DateTime.Today;

    private static void CopyCard(PatientRequest input, Patient patient)
    {
        patient.Name = input.Name;
        patient.BirthDate = input.BirthDate.Date;
        patient.Phone = input.Phone;
        patient.Email = input.Email;
        patient.BloodType = input.BloodType;
        patient.Revision = Guid.NewGuid();
    }
}
