using System.Security.Cryptography;
using System.Text;

namespace MedicalApi.Security;

public static class ActivationCode
{
    public static string Hash(string code) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(code.ToUpperInvariant())));

    public static bool Matches(string code, string expectedHash) =>
        CryptographicOperations.FixedTimeEquals(
            Convert.FromHexString(Hash(code)),
            Convert.FromHexString(expectedHash));
}
