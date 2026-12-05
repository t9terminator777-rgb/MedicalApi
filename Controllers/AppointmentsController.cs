using MedicalApi.Data;
using MedicalApi.Models;
using MedicalApi.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;

namespace MedicalApi.Controllers;

// Дополнительный модуль клиники: запись пациента на приём к врачу.
[ApiController]
[Authorize]
[Route("api/[controller]")]
public class AppointmentsController(MedicalDbContext db) : ControllerBase
{
    [Authorize(Roles = Roles.All)]
    [HttpGet]
    public ActionResult<IEnumerable<Appointment>> GetAll([FromQuery] int? patientId)
    {
        if (User.IsInRole(Roles.Patient))
        {
            if (User.GetPatientId() is not int ownId || (patientId.HasValue && patientId != ownId))
                return Forbid();
            patientId = ownId;
        }
        IQueryable<Appointment> appointments = db.Appointments.AsNoTracking();
        if (patientId.HasValue)
            appointments = appointments.Where(item => item.PatientId == patientId.Value);
        return Ok(appointments.OrderBy(item => item.ScheduledAt).ToList());
    }

    [Authorize(Roles = Roles.All)]
    [HttpGet("{id:int}")]
    public ActionResult<Appointment> GetById(int id)
    {
        var appointment = db.Appointments.FirstOrDefault(item => item.Id == id);
        if (appointment is null)
            return User.IsInRole(Roles.Patient) ? Forbid() : NotFound();
        return User.CanReadPatient(appointment.PatientId) ? Ok(appointment) : Forbid();
    }

    [Authorize(Roles = Roles.Reception)]
    [HttpPost]
    public ActionResult<Appointment> Create(AppointmentRequest request)
    {
        var validation = ValidateRequest(request);
        if (validation is not null)
            return BadRequest(new { message = validation });

        var appointment = new Appointment
        {
            PatientId = request.PatientId,
            DoctorName = request.DoctorName,
            ScheduledAt = request.ScheduledAt.ToUniversalTime(),
            Reason = request.Reason
        };
        db.Appointments.Add(appointment);
        db.SaveChanges();
        return CreatedAtAction(nameof(GetById), new { id = appointment.Id }, appointment);
    }

    [Authorize(Roles = Roles.Reception)]
    [HttpPut("{id:int}")]
    public ActionResult<Appointment> Update(int id, AppointmentRequest request)
    {
        var appointment = db.Appointments.FirstOrDefault(item => item.Id == id);
        if (appointment is null)
            return NotFound(new { message = $"Запись с Id {id} не найдена." });

        var validation = ValidateRequest(request);
        if (validation is not null)
            return BadRequest(new { message = validation });

        appointment.PatientId = request.PatientId;
        appointment.DoctorName = request.DoctorName;
        appointment.ScheduledAt = request.ScheduledAt.ToUniversalTime();
        appointment.Reason = request.Reason;
        db.SaveChanges();
        return Ok(appointment);
    }

    [Authorize(Roles = Roles.ChiefDoctor)]
    [HttpDelete("{id:int}")]
    public IActionResult Delete(int id)
    {
        var appointment = db.Appointments.FirstOrDefault(item => item.Id == id);
        if (appointment is null)
            return NotFound(new { message = $"Запись с Id {id} не найдена." });

        db.Appointments.Remove(appointment);
        db.SaveChanges();
        return NoContent();
    }

    private string? ValidateRequest(AppointmentRequest request)
    {
        if (!db.Patients.Any(item => item.Id == request.PatientId))
            return $"Пациент с Id {request.PatientId} не найден.";
        if (request.ScheduledAt == default || request.ScheduledAt.ToUniversalTime() < DateTime.UtcNow)
            return "Укажите дату и время приёма в будущем.";
        return null;
    }
}
