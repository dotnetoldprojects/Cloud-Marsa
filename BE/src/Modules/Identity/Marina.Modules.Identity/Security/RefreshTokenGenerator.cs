using System.Security.Cryptography;
using System.Text;

namespace Marina.Modules.Identity.Security;

internal static class RefreshTokenGenerator
{
    public static string Generate() => Base64UrlEncode(RandomNumberGenerator.GetBytes(64));

    public static byte[] Hash(string token) => SHA256.HashData(Encoding.UTF8.GetBytes(token));

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
