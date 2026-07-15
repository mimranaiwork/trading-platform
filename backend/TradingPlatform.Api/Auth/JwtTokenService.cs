using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace TradingPlatform.Api.Auth;

/// <summary>
/// Minimal JWT (HS256) issuer + validator using only System.Security.Cryptography
/// and System.Text.Json — no Microsoft.AspNetCore.Authentication.JwtBearer needed.
///
/// This is fully functional, not a stub: it produces and verifies real,
/// standards-compliant JWTs. For production, swapping to the official
/// JwtBearer middleware (once NuGet is reachable) gets you extras like
/// automatic claims-principal wiring, refresh-token flows, and JWKS/OIDC
/// support — but the token format and signature scheme here are compatible.
/// </summary>
public class JwtTokenService
{
    private readonly byte[] _key;
    private readonly string _issuer;
    private readonly TimeSpan _lifetime;

    public JwtTokenService(IConfiguration config)
    {
        var secret = config["Jwt:Secret"] ?? "dev-secret-change-me-before-production-1234567890";
        _key = Encoding.UTF8.GetBytes(secret);
        _issuer = config["Jwt:Issuer"] ?? "TradingPlatform.Api";
        _lifetime = TimeSpan.FromHours(8);
    }

    public string GenerateToken(string userId, string username, string role)
    {
        var header = Base64UrlEncode(JsonSerializer.SerializeToUtf8Bytes(new
        {
            alg = "HS256",
            typ = "JWT",
        }));

        var now = DateTimeOffset.UtcNow;
        var payload = Base64UrlEncode(JsonSerializer.SerializeToUtf8Bytes(new
        {
            // Use the standard claim name that ClaimTypes.NameIdentifier maps to
            sub = userId,
            // http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier
            nameid = userId,
            name = username,
            role,
            iss = _issuer,
            iat = now.ToUnixTimeSeconds(),
            exp = now.Add(_lifetime).ToUnixTimeSeconds(),
        }));

        var signature = Sign($"{header}.{payload}");
        return $"{header}.{payload}.{signature}";
    }

    public bool TryValidate(string token, out JwtPrincipal? principal)
    {
        principal = null;
        var parts = token.Split('.');
        if (parts.Length != 3) return false;

        var expectedSig = Sign($"{parts[0]}.{parts[1]}");
        if (!CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(expectedSig), Encoding.UTF8.GetBytes(parts[2])))
            return false;

        var payloadJson = Base64UrlDecode(parts[1]);
        var claims = JsonSerializer.Deserialize<JsonElement>(payloadJson);

        var exp = claims.GetProperty("exp").GetInt64();
        if (DateTimeOffset.UtcNow.ToUnixTimeSeconds() > exp) return false;

        principal = new JwtPrincipal(
            UserId: claims.GetProperty("sub").GetString() ?? "",
            Username: claims.GetProperty("name").GetString() ?? "",
            Role: claims.GetProperty("role").GetString() ?? "trader"
        );
        return true;
    }

    private string Sign(string data)
    {
        using var hmac = new HMACSHA256(_key);
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(data));
        return Base64UrlEncode(hash);
    }

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).Replace('+', '-').Replace('/', '_').TrimEnd('=');

    private static byte[] Base64UrlDecode(string input)
    {
        var s = input.Replace('-', '+').Replace('_', '/');
        switch (s.Length % 4)
        {
            case 2: s += "=="; break;
            case 3: s += "="; break;
        }
        return Convert.FromBase64String(s);
    }
}

public record JwtPrincipal(string UserId, string Username, string Role);

/// <summary>HMAC-SHA256 password hashing with a random per-user salt (PBKDF2-lite, BCL-only).</summary>
public static class PasswordHasher
{
    public static string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2(
            Encoding.UTF8.GetBytes(password), salt, 100_000, HashAlgorithmName.SHA256, 32);
        return $"{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hash)}";
    }

    public static bool Verify(string password, string stored)
    {
        var parts = stored.Split('.');
        if (parts.Length != 2) return false;
        var salt = Convert.FromBase64String(parts[0]);
        var expectedHash = Convert.FromBase64String(parts[1]);
        var actualHash = Rfc2898DeriveBytes.Pbkdf2(
            Encoding.UTF8.GetBytes(password), salt, 100_000, HashAlgorithmName.SHA256, 32);
        return CryptographicOperations.FixedTimeEquals(expectedHash, actualHash);
    }
}
