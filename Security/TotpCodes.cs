using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.DataProtection;

namespace MedicalApi.Security;

public sealed class TotpCodes(IDataProtectionProvider dataProtection)
{
    private readonly IDataProtector protector = dataProtection.CreateProtector("MedicalApi.Totp.v1");

    public (string ProtectedSecret, string Base32) CreateSecret()
    {
        var bytes = RandomNumberGenerator.GetBytes(20);
        return (protector.Protect(Convert.ToBase64String(bytes)), ToBase32(bytes));
    }

    public long? MatchStep(string encrypted, string? code, DateTimeOffset now, long? lastStep = null)
    {
        if (code is not { Length: 6 } || code.Any(c => c is < '0' or > '9'))
            return null;

        var key = Convert.FromBase64String(protector.Unprotect(encrypted));
        var current = now.ToUnixTimeSeconds() / 30;
        var input = Encoding.ASCII.GetBytes(code);
        for (var step = current - 1; step <= current + 1; step++)
        {
            if (step > (lastStep ?? -1) &&
                CryptographicOperations.FixedTimeEquals(input, Encoding.ASCII.GetBytes(Compute(key, step))))
                return step;
        }

        return null;
    }

    private static string Compute(byte[] key, long step)
    {
        Span<byte> counter = stackalloc byte[8];
        BinaryPrimitives.WriteInt64BigEndian(counter, step);
        var hash = HMACSHA1.HashData(key, counter);
        int offset = hash[^1] & 15;
        int number = BinaryPrimitives.ReadInt32BigEndian(hash.AsSpan(offset, 4)) & int.MaxValue;
        return (number % 1_000_000).ToString("D6", CultureInfo.InvariantCulture);
    }

    private static string ToBase32(byte[] data)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var result = new StringBuilder();
        int buffer = 0;
        int bits = 0;
        foreach (var value in data)
        {
            buffer = (buffer << 8) | value;
            bits += 8;
            while (bits >= 5)
            {
                bits -= 5;
                result.Append(alphabet[(buffer >> bits) & 31]);
            }
        }
        if (bits > 0)
            result.Append(alphabet[(buffer << (5 - bits)) & 31]);
        return result.ToString();
    }
}
