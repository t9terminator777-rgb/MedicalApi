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
public class SpravkaTypesController(MedicalDbContext db) : ControllerBase
{
    [Authorize(Roles = Roles.Staff)]
    [HttpGet]
    public ActionResult<IEnumerable<SpravkaType>> GetAll() => Ok(db.SpravkaTypes.AsNoTracking().OrderBy(t => t.Id).ToList());

    [Authorize(Roles = Roles.Staff)]
    [HttpGet("{id:int}")]
    public ActionResult<SpravkaType> GetById(int id)
    {
        var type = db.SpravkaTypes.FirstOrDefault(item => item.Id == id);
        return type is null ? NotFound() : Ok(type);
    }

    [Authorize(Roles = Roles.ChiefDoctor)]
    [HttpPost]
    public ActionResult<SpravkaType> Create(SpravkaType type)
    {
        type.Id = 0;
        db.SpravkaTypes.Add(type);
        db.SaveChanges();
        return CreatedAtAction(nameof(GetById), new { id = type.Id }, type);
    }

    [Authorize(Roles = Roles.ChiefDoctor)]
    [HttpPut("{id:int}")]
    public ActionResult<SpravkaType> Update(int id, SpravkaType input)
    {
        var type = db.SpravkaTypes.FirstOrDefault(item => item.Id == id);
        if (type is null)
            return NotFound(new { message = $"Вид справки с Id {id} не найден." });

        type.Name = input.Name;
        type.Price = input.Price;
        type.ValidDays = input.ValidDays;
        db.SaveChanges();
        return Ok(type);
    }

    [Authorize(Roles = Roles.ChiefDoctor)]
    [HttpDelete("{id:int}")]
    public IActionResult Delete(int id)
    {
        var type = db.SpravkaTypes.FirstOrDefault(item => item.Id == id);
        if (type is null)
            return NotFound(new { message = $"Вид справки с Id {id} не найден." });
        if (db.Spravki.Any(item => item.SpravkaTypeId == id))
            return Conflict(new { message = "Нельзя удалить вид справки, который уже использован." });

        db.SpravkaTypes.Remove(type);
        db.SaveChanges();
        return NoContent();
    }
}
