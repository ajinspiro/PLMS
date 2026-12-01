using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace PLMS.Domain.Common;

/// <summary>Single-use tokens are stored as hashes. The plain token is shown once.</summary>
public static class SecureToken
{
    public static (string Token, string Hash) Generate()
    {
        var token = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        return (token, Hash(token));
    }

    public static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    public static bool Matches(string token, string expectedHash) =>
        CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(Hash(token)),
            Encoding.UTF8.GetBytes(expectedHash));
}
