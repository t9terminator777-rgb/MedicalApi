using MedicalApi.Data;
using MedicalApi.Models;
using MedicalApi.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;

namespace MedicalApi.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public class SpravkiController(MedicalDbContext db) : ControllerBase
{
    // Можно отфильтровать по пациенту или части названия и отсортировать по цене/дате.
    [Authorize(Roles = Roles.PatientAndClinical)]
    [HttpGet]
    public async Task<ActionResult<IEnumerable<Spravka>>> GetAll(
        [FromQuery] int? patientId,
        [FromQuery] string? search,
        [FromQuery] string? sortBy,
        [FromQuery] string? order = "asc", CancellationToken ct = default)
    {
        if (User.IsInRole(Roles.Patient))
        {
            if (User.GetPatientId() is not int ownId || (patientId.HasValue && patientId != ownId))
                return Forbid();
            patientId = ownId;
        }
        IQueryable<Spravka> result = db.Spravki.AsNoTracking();
        if (patientId.HasValue)
            result = result.Where(item => item.PatientId == patientId.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            string pattern = search.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_");
            result = result.Where(item => EF.Functions.ILike(item.Name, "%" + pattern + "%"));
        }

        var descending = string.Equals(order, "desc", StringComparison.OrdinalIgnoreCase);
        result = (sortBy ?? "id").ToLowerInvariant() switch
        {
            "price" => descending ? result.OrderByDescending(item => item.Price) : result.OrderBy(item => item.Price),
            "date" => descending ? result.OrderByDescending(item => item.IssuedAt) : result.OrderBy(item => item.IssuedAt),
            _ => descending ? result.OrderByDescending(item => item.Id) : result.OrderBy(item => item.Id)
        };

        return Ok(await result.ToListAsync(ct));
    }

    [Authorize(Roles = Roles.PatientAndClinical)]
    [HttpGet("{id:int}")]
    public async Task<ActionResult<Spravka>> GetById(int id, CancellationToken ct)
    {
        var spravka = await db.Spravki.FindAsync([id], ct);
        if (spravka is null)
            return User.IsInRole(Roles.Patient) ? Forbid() : NotFound();
        return User.CanReadPatient(spravka.PatientId) ? Ok(spravka) : Forbid();
    }

    [Authorize(Roles = Roles.Clinical)]
    [HttpPost]
    public ActionResult<Spravka> Create(SpravkaRequest request)
    {
        var patient = db.Patients.FirstOrDefault(item => item.Id == request.PatientId);
        if (patient is null)
            return BadRequest(new { message = $"Пациент с Id {request.PatientId} не найден." });

        var type = db.SpravkaTypes.FirstOrDefault(item => item.Id == request.SpravkaTypeId);
        if (type is null)
            return BadRequest(new { message = $"Вид справки с Id {request.SpravkaTypeId} не найден." });

        var issuedAt = request.IssuedAt ?? DateTime.Now;
        if (issuedAt > DateTime.Now)
            return BadRequest(new { message = "Дата выдачи не может находиться в будущем." });

        var spravka = new Spravka
        {
            PatientId = patient.Id,
            SpravkaTypeId = type.Id,
            Name = type.Name,
            Price = type.Price,
            IssuedAt = DateTime.SpecifyKind(issuedAt, DateTimeKind.Unspecified)
        };
        db.Spravki.Add(spravka);
        db.SaveChanges();
        return CreatedAtAction(nameof(GetById), new { id = spravka.Id }, spravka);
    }

    [Authorize(Roles = Roles.Clinical)]
    [HttpPut("{id:int}")]
    public ActionResult<Spravka> Update(int id, SpravkaRequest request)
    {
        var spravka = db.Spravki.Find(id);
        if (spravka is null)
            return NotFound(new { message = $"Справка с Id {id} не найдена." });
        var patient = db.Patients.FirstOrDefault(item => item.Id == request.PatientId);
        if (patient is null)
            return BadRequest(new { message = $"Пациент с Id {request.PatientId} не найден." });
        var type = db.SpravkaTypes.FirstOrDefault(item => item.Id == request.SpravkaTypeId);
        if (type is null)
            return BadRequest(new { message = $"Вид справки с Id {request.SpravkaTypeId} не найден." });

        var issuedAt = request.IssuedAt ?? spravka.IssuedAt;
        if (issuedAt > DateTime.Now)
            return BadRequest(new { message = "Дата выдачи не может находиться в будущем." });

        spravka.PatientId = patient.Id;
        spravka.SpravkaTypeId = type.Id;
        spravka.Name = type.Name;
        spravka.Price = type.Price;
        spravka.IssuedAt = DateTime.SpecifyKind(issuedAt, DateTimeKind.Unspecified);
        db.SaveChanges();
        return Ok(spravka);
    }

    [Authorize(Roles = Roles.ChiefDoctor)]
    [HttpDelete("{id:int}")]
    public IActionResult Delete(int id)
    {
        var spravka = db.Spravki.Find(id);
        if (spravka is null)
            return NotFound(new { message = $"Справка с Id {id} не найдена." });

        db.Spravki.Remove(spravka);
        db.SaveChanges();
        return NoContent();
    }
}
