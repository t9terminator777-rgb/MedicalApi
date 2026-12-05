using MedicalApi.Data;
using MedicalApi.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MedicalApi.Controllers;

[ApiController]
[Authorize(Roles = Roles.Patient)]
[Route("api/me")]
public class MeController(MedicalDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetCard(CancellationToken ct)
    {
        if (User.GetPatientId() is not int patientId)
            return Forbid();

        var patient = await db.Patients.FindAsync([patientId], ct);
        return patient is null ? NotFound() : Ok(patient);
    }

    [HttpGet("spravki")]
    public async Task<IActionResult> GetSpravki(CancellationToken ct)
    {
        if (User.GetPatientId() is not int patientId)
            return Forbid();

        return Ok(await db.Spravki.AsNoTracking().Where(s => s.PatientId == patientId).OrderBy(s => s.Id).ToListAsync(ct));
    }
}
