using System.ComponentModel.DataAnnotations;
using MedicalApi.Security;

namespace MedicalApi.Models;

public sealed class Account
{
    public int Id { get; set; }
    [MaxLength(32)]
    public string Login { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    [MaxLength(16)]
    public string Role { get; set; } = Roles.Patient;
    public int? PatientId { get; set; }
    public int FailedLogins { get; set; }
    public DateTimeOffset? LockedUntil { get; set; }
    public string? TwoFactorSecret { get; set; }
    public string? PendingTwoFactorSecret { get; set; }
    public DateTimeOffset? PendingTwoFactorUntil { get; set; }
    public long? LastTotpStep { get; set; }
    public bool Disabled { get; set; }
    public Guid SessionVersion { get; set; } = Guid.NewGuid();
    public Guid Revision { get; set; } = Guid.NewGuid();
}
