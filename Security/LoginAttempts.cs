using MedicalApi.Models;
using Microsoft.AspNetCore.Identity;
using System.Security.Cryptography;

namespace MedicalApi.Security;

public sealed class LoginAttempts(IPasswordHasher<Account> passwords)
{
    private const int Limit = 5;
    private static readonly Account UnknownUser = CreateUnknownUser();

    public PasswordVerificationResult Verify(Account? account, string password) =>
        passwords.VerifyHashedPassword(account ?? UnknownUser, (account ?? UnknownUser).PasswordHash, password);

    public static void RecordFailure(Account account, DateTimeOffset now)
    {
        if (++account.FailedLogins >= Limit)
        {
            account.LockedUntil = now.AddMinutes(5);
            account.FailedLogins = 0;
        }

        account.Revision = Guid.NewGuid();
    }

    public static void Reset(Account account)
    {
        account.FailedLogins = 0;
        account.LockedUntil = null;
        account.Revision = Guid.NewGuid();
    }

    private static Account CreateUnknownUser()
    {
        var account = new Account();
        account.PasswordHash = new PasswordHasher<Account>().HashPassword(
            account, Convert.ToHexString(RandomNumberGenerator.GetBytes(32)));
        return account;
    }
}
