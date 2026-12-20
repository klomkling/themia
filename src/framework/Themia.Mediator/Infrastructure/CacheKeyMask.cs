using System.Security.Cryptography;
using System.Text;

namespace Themia.Mediator.Infrastructure;

/// <summary>Stands in for a cache key in logs: a key embeds the serialized request, which may hold personal data.</summary>
internal static class CacheKeyMask
{
    private const int HashLength = 16;

    // Keyed, so a guessable key (an e-mail, a phone number) cannot be recovered from the log by hashing candidates.
    // Random per process: a value correlates entries of one process run only.
    private static readonly byte[] Secret = RandomNumberGenerator.GetBytes(HMACSHA256.HashSizeInBytes);

    public static string Hash(string key) =>
        "hmac:" + Convert.ToHexString(HMACSHA256.HashData(Secret, Encoding.UTF8.GetBytes(key)))[..HashLength];
}
