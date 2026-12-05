using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace MedicalApi.Models;

public class Patient
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Укажите имя пациента.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "Имя должно содержать от 2 до 100 символов.")]
    public string Name { get; set; } = string.Empty;

    public DateTime BirthDate { get; set; }

    [Phone(ErrorMessage = "Укажите телефон в корректном формате.")]
    public string? Phone { get; set; }

    [EmailAddress(ErrorMessage = "Укажите корректный email.")]
    public string? Email { get; set; }

    [StringLength(10, ErrorMessage = "Группа крови слишком длинная.")]
    public string? BloodType { get; set; }
    [JsonIgnore, MaxLength(14)]
    public string? Pin { get; set; }
    [JsonIgnore, MaxLength(64)]
    public string? ActivationHash { get; set; }
    [JsonIgnore]
    public DateTimeOffset? ActivationExpiresAt { get; set; }
    [JsonIgnore]
    public Guid Revision { get; set; }
}
