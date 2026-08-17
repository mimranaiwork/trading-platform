using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace TradingPlatform.Api.Services.Gtn;

/// <summary>
/// Implements GTN's server-to-server auth flow: mint an RS256-signed JWT "assertion"
/// with the institution's private key, exchange it at POST auth/token for an access
/// token, then keep that token fresh (refresh, or re-authenticate if refresh fails).
///
/// Hand-rolled with only System.Security.Cryptography + System.Text.Json — same
/// no-NuGet-required approach as Auth/JwtTokenService.cs.
/// </summary>
public class GtnAuthService
{
    private readonly HttpClient _http;
    private readonly GtnOptions _options;
    private readonly SemaphoreSlim _lock = new(1, 1);

    private string? _accessToken;
    private string? _refreshToken;
    private DateTimeOffset _accessTokenExpiresAt = DateTimeOffset.MinValue;

    public GtnAuthService(IHttpClientFactory httpClientFactory, IOptions<GtnOptions> options)
    {
        _http = httpClientFactory.CreateClient("GtnTrading");
        _options = options.Value;
    }

    public async Task<string> GetAccessTokenAsync(CancellationToken ct = default)
    {
        if (_accessToken is not null && DateTimeOffset.UtcNow < _accessTokenExpiresAt - TimeSpan.FromSeconds(30))
            return _accessToken;

        await _lock.WaitAsync(ct);
        try
        {
            if (_accessToken is not null && DateTimeOffset.UtcNow < _accessTokenExpiresAt - TimeSpan.FromSeconds(30))
                return _accessToken;

            if (_refreshToken is not null)
            {
                try
                {
                    await RefreshAsync(ct);
                    return _accessToken!;
                }
                catch
                {
                    // Refresh token expired/invalid — fall through to a full re-auth.
                }
            }

            await AuthenticateAsync(ct);
            return _accessToken!;
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task AuthenticateAsync(CancellationToken ct)
    {
        if (string.IsNullOrEmpty(_options.AppKey) || string.IsNullOrEmpty(_options.PrivateKeyBase16))
            throw new InvalidOperationException(
                "GTN credentials are not configured — set Gtn__AppKey / Gtn__AppSecret / Gtn__PrivateKeyBase16 (see .env).");

        var assertion = BuildAssertion();

        using var req = new HttpRequestMessage(HttpMethod.Post, "auth/token")
        {
            Content = new StringContent(
                JsonSerializer.Serialize(new { assertion }), Encoding.UTF8, "application/json"),
        };
        req.Headers.Add("Throttle-Key", _options.AppKey);
        req.Headers.Authorization = new AuthenticationHeaderValue("Basic",
            Convert.ToBase64String(Encoding.UTF8.GetBytes($"{_options.AppKey}:{_options.AppSecret}")));

        using var resp = await _http.SendAsync(req, ct);
        var body = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode)
            throw new InvalidOperationException($"GTN auth failed ({(int)resp.StatusCode}): {body}");

        ApplyTokenResponse(body);
    }

    private async Task RefreshAsync(CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, "auth/token/refresh")
        {
            Content = new StringContent(
                JsonSerializer.Serialize(new { refreshToken = _refreshToken }), Encoding.UTF8, "application/json"),
        };
        req.Headers.Add("Throttle-Key", _options.AppKey);

        using var resp = await _http.SendAsync(req, ct);
        var body = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode)
            throw new InvalidOperationException($"GTN token refresh failed ({(int)resp.StatusCode}): {body}");

        ApplyTokenResponse(body);
    }

    private void ApplyTokenResponse(string json)
    {
        var el = JsonSerializer.Deserialize<JsonElement>(json);
        _accessToken = ReadString(el, "accessToken", "access_token", "token")
            ?? throw new InvalidOperationException($"GTN token response missing accessToken: {json}");
        _refreshToken = ReadString(el, "refreshToken", "refresh_token") ?? _refreshToken;

        var expiresIn = ReadNumber(el, "expiresIn", "expires_in");
        _accessTokenExpiresAt = expiresIn is > 0
            ? DateTimeOffset.UtcNow.AddSeconds(expiresIn.Value)
            : ExpiryFromJwt(_accessToken) ?? DateTimeOffset.UtcNow.AddMinutes(10);
    }

    private static string? ReadString(JsonElement el, params string[] names)
    {
        foreach (var name in names)
            if (el.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String)
                return v.GetString();
        return null;
    }

    private static double? ReadNumber(JsonElement el, params string[] names)
    {
        foreach (var name in names)
            if (el.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number)
                return v.GetDouble();
        return null;
    }

    private static DateTimeOffset? ExpiryFromJwt(string? jwt)
    {
        if (string.IsNullOrEmpty(jwt)) return null;
        var parts = jwt.Split('.');
        if (parts.Length < 2) return null;
        try
        {
            var payload = JsonSerializer.Deserialize<JsonElement>(Base64UrlDecode(parts[1]));
            return payload.TryGetProperty("exp", out var exp) && exp.ValueKind == JsonValueKind.Number
                ? DateTimeOffset.FromUnixTimeSeconds(exp.GetInt64())
                : null;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Builds the RS256 "assertion" JWT per GTN's spec: iss = App Key, instCode = institution
    /// code, userId = this backend's instance id, signed with the FinTech's PKCS#8 private key.
    /// </summary>
    private string BuildAssertion()
    {
        var now = DateTimeOffset.UtcNow;
        var header = new { alg = "RS256", typ = "JWT" };
        var payload = new
        {
            iss = _options.AppKey,
            instCode = _options.InstitutionCode,
            userId = _options.UserId,
            iat = now.ToUnixTimeSeconds(),
            nbf = now.ToUnixTimeSeconds(),
            exp = now.AddMinutes(5).ToUnixTimeSeconds(),
        };

        var encodedHeader = Base64UrlEncode(JsonSerializer.SerializeToUtf8Bytes(header));
        var encodedPayload = Base64UrlEncode(JsonSerializer.SerializeToUtf8Bytes(payload));
        var signingInput = $"{encodedHeader}.{encodedPayload}";

        using var rsa = RSA.Create();
        rsa.ImportPkcs8PrivateKey(Convert.FromHexString(_options.PrivateKeyBase16), out _);
        var signature = rsa.SignData(
            Encoding.UTF8.GetBytes(signingInput), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);

        return $"{signingInput}.{Base64UrlEncode(signature)}";
    }

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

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
