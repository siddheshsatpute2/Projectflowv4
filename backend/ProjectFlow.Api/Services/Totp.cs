using System.Security.Cryptography;
using System.Text;

namespace ProjectFlow.Api.Services;

/// <summary>
/// Time-based one-time passwords (RFC 6238) compatible with Google Authenticator,
/// Microsoft Authenticator and Authy. No external package required.
/// </summary>
public static class Totp
{
    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
    private const int StepSeconds = 30;
    private const int Digits = 6;

    public static string GenerateSecret(int bytes = 20)
        => Base32Encode(RandomNumberGenerator.GetBytes(bytes));

    public static string ComputeCode(string secret, long timeStep)
    {
        var key = Base32Decode(secret);
        var counter = BitConverter.GetBytes(timeStep);
        if (BitConverter.IsLittleEndian) Array.Reverse(counter);

        using var hmac = new HMACSHA1(key);
        var hash = hmac.ComputeHash(counter);

        var offset = hash[^1] & 0x0F;
        var binary = ((hash[offset] & 0x7F) << 24)
                     | ((hash[offset + 1] & 0xFF) << 16)
                     | ((hash[offset + 2] & 0xFF) << 8)
                     | (hash[offset + 3] & 0xFF);

        return (binary % (int)Math.Pow(10, Digits)).ToString("D" + Digits);
    }

    /// <summary>Accepts the current code and one step either side (clock drift).</summary>
    public static bool Verify(string secret, string? code, int window = 1)
    {
        if (string.IsNullOrWhiteSpace(secret) || string.IsNullOrWhiteSpace(code)) return false;
        var candidate = code.Trim().Replace(" ", string.Empty);
        if (candidate.Length != Digits) return false;

        var current = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / StepSeconds;
        for (var i = -window; i <= window; i++)
        {
            var expected = ComputeCode(secret, current + i);
            if (CryptographicOperations.FixedTimeEquals(
                    Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(candidate)))
                return true;
        }
        return false;
    }

    public static string BuildUri(string issuer, string account, string secret)
        => $"otpauth://totp/{Uri.EscapeDataString(issuer)}:{Uri.EscapeDataString(account)}" +
           $"?secret={secret}&issuer={Uri.EscapeDataString(issuer)}&digits={Digits}&period={StepSeconds}";

    private static string Base32Encode(byte[] data)
    {
        var output = new StringBuilder((data.Length * 8 + 4) / 5);
        int buffer = data[0], bitsLeft = 8, index = 1;

        while (true)
        {
            if (bitsLeft > 5)
            {
                bitsLeft -= 5;
                output.Append(Alphabet[(buffer >> bitsLeft) & 31]);
            }
            else
            {
                output.Append(Alphabet[(buffer << (5 - bitsLeft)) & 31]);
                if (index >= data.Length) break;
                buffer = data[index++];
                bitsLeft += 8;
            }
        }
        return output.ToString();
    }

    private static byte[] Base32Decode(string input)
    {
        var text = input.Trim().TrimEnd('=').ToUpperInvariant();
        var bytes = new List<byte>(text.Length * 5 / 8);
        int buffer = 0, bitsLeft = 0;

        foreach (var character in text)
        {
            var value = Alphabet.IndexOf(character);
            if (value < 0) continue;
            buffer = (buffer << 5) | value;
            bitsLeft += 5;
            if (bitsLeft >= 8)
            {
                bitsLeft -= 8;
                bytes.Add((byte)((buffer >> bitsLeft) & 0xFF));
            }
        }
        return bytes.ToArray();
    }
}
