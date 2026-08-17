namespace TradingPlatform.Api.Services.Gtn;

/// <summary>
/// GTN (Global Trading Network) sandbox configuration — the API Al Jazira Capital's
/// sandbox exposes for trading and market data. Non-secret values (URLs, institution
/// code) live in appsettings.json; AppKey/AppSecret/PrivateKeyBase16 must come from
/// environment variables (see root .env) and are never committed.
/// </summary>
public class GtnOptions
{
    public string InstitutionCode { get; set; } = "";
    public string AppKey { get; set; } = "";
    public string AppSecret { get; set; } = "";

    /// <summary>PKCS#8 RSA private key, Base16 (hex) encoded — used to sign the auth assertion JWT.</summary>
    public string PrivateKeyBase16 { get; set; } = "";

    /// <summary>Arbitrary unique id for this backend instance, sent as the "userId" assertion claim.</summary>
    public string UserId { get; set; } = "trading-platform-api";

    public string TradingBaseUrl { get; set; } = "https://sandbox.globaltradingnetwork.com/trade/";
    public string MarketDataBaseUrl { get; set; } = "https://sandbox.globaltradingnetwork.com/market-data/";
}
