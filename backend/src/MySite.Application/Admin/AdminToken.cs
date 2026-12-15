using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace MySite.Application.Admin;

/// <summary>Creates opaque session tokens and hashes them for storage.</summary>
internal static class AdminToken
{
    private const int TokenSize = 32;

    internal static string Create() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(TokenSize));

    internal static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    internal static string? HashOrNull(string? token) =>
        string.IsNullOrWhiteSpace(token) ? null : Hash(token);
}
