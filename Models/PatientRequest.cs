using System.ComponentModel.DataAnnotations;

namespace MedicalApi.Models;

public sealed class PatientRequest
{
    [Required, StringLength(100, MinimumLength = 2)]
    public string Name { get; init; } = "";
    public DateTime BirthDate { get; init; }
    [Phone]
    public string? Phone { get; init; }
    [EmailAddress]
    public string? Email { get; init; }
    [StringLength(10)]
    public string? BloodType { get; init; }
}
