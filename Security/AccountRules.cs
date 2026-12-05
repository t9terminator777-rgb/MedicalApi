using System.Text.RegularExpressions;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace MedicalApi.Security;

public static partial class AccountRules
{
    [GeneratedRegex("\\A[a-zA-Z][a-zA-Z0-9_]{2,31}\\z")]
    private static partial Regex LoginPattern();

    private static readonly HashSet<string> CommonPasswords = new(StringComparer.OrdinalIgnoreCase)
    {
        "password123!", "password1234", "qwerty123456", "qwerty12345!", "123456789012", "administrator"
    };

    public static string NormalizeLogin(string login) => login.ToLowerInvariant();

    public static string? Validate(string login, string password)
    {
        if (!LoginPattern().IsMatch(login))
            return "Логин должен содержать от 3 до 32 латинских букв, цифр или знаков _. Начните с буквы.";
        if (password.Length < 12 || password.Length > 128)
            return "Пароль должен содержать от 12 до 128 символов.";
        if (!password.Any(char.IsLetter) || !password.Any(char.IsDigit))
            return "Добавьте в пароль хотя бы одну букву и одну цифру.";
        if (CommonPasswords.Contains(password) || password.Contains(login, StringComparison.OrdinalIgnoreCase))
            return "Придумайте пароль без логина и распространённых комбинаций.";
        return null;
    }

    public static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };

    public static int? GetAccountId(this ClaimsPrincipal user) =>
        int.TryParse(user.FindFirstValue("sub"), out var id) && id > 0 ? id : null;

    public static int? GetPatientId(this ClaimsPrincipal user) =>
        int.TryParse(user.FindFirstValue("patientId"), out var id) && id > 0 ? id : null;

    public static bool CanReadPatient(this ClaimsPrincipal user, int patientId) =>
        !user.IsInRole(Roles.Patient) || user.GetPatientId() == patientId;
}
