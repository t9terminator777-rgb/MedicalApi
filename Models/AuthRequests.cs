using System.ComponentModel.DataAnnotations;

namespace MedicalApi.Models;

public sealed record RegisterRequest(
    [property: Required, StringLength(32)] string Login,
    [property: Required, StringLength(128)] string Password,
    [property: Required, RegularExpression("^[0-9]{14}$")] string Pin,
    [property: Required, StringLength(32, MinimumLength = 32)] string ActivationCode);

public sealed record LoginRequest(
    [property: Required, StringLength(32)] string Login,
    [property: Required, StringLength(128)] string Password,
    string? Code);

public sealed record TotpRequest(string? Code);

public sealed record RoleRequest([property: Required, StringLength(16)] string Role);

public sealed record StaffRequest(
    [property: Required, StringLength(32)] string Login,
    [property: Required, StringLength(128)] string Password,
    [property: Required, StringLength(16)] string Role);

public sealed record DisableAccountRequest(bool Disabled);
public sealed record PasswordRequest([property: Required, StringLength(128)] string Password);
