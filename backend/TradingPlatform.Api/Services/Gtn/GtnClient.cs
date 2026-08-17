using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using TradingPlatform.Api.Models;

namespace TradingPlatform.Api.Services.Gtn;

/// <summary>
/// Thin wrapper over the GTN sandbox Trading and Market Data REST APIs. Every call
/// attaches the Throttle-Key (App Key) and a live Bearer access token from
/// <see cref="GtnAuthService"/>. Responses are returned as raw JSON — the sandbox
/// response shapes for read endpoints are large/varied, so we pass them through to
/// the caller rather than re-modeling every field.
/// </summary>
public class GtnClient
{
    private readonly HttpClient _trading;
    private readonly HttpClient _marketData;
    private readonly GtnAuthService _auth;
    private readonly GtnOptions _options;
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public GtnClient(IHttpClientFactory httpClientFactory, GtnAuthService auth, Microsoft.Extensions.Options.IOptions<GtnOptions> options)
    {
        _trading = httpClientFactory.CreateClient("GtnTrading");
        _marketData = httpClientFactory.CreateClient("GtnMarketData");
        _auth = auth;
        _options = options.Value;
    }

    // ── Trading: orders ──────────────────────────────────────────────────────

    public Task<string> CreateOrderAsync(GtnCreateOrderRequest req, CancellationToken ct = default) =>
        SendTradingAsync(HttpMethod.Post, "fo/v1.2.1/order/create", req, ct);

    public Task<string> AmendOrderAsync(GtnAmendOrderRequest req, CancellationToken ct = default) =>
        SendTradingAsync(HttpMethod.Post, "fo/v1.2.1/order/amend", req, ct);

    public Task<string> CancelOrderAsync(GtnCancelOrderRequest req, CancellationToken ct = default) =>
        SendTradingAsync(HttpMethod.Post, "fo/v1.2.1/order/cancel", req, ct);

    public Task<string> EstimateChargesAsync(GtnOrderChargesRequest req, CancellationToken ct = default) =>
        SendTradingAsync(HttpMethod.Post, "fo/v1.2.1/order/charges", req, ct);

    public Task<string> GetOrderAsync(
        string? orderId = null, string? orderReferenceId = null, string? externalOrderId = null,
        string? securityType = null, CancellationToken ct = default) =>
        GetTradingAsync("fo/v1.2.1/order", ct,
            ("orderId", orderId), ("orderReferenceId", orderReferenceId),
            ("externalOrderId", externalOrderId), ("securityType", securityType));

    public Task<string> SearchOrdersAsync(
        string? customerNumber = null, string? accountNumber = null, string? cashAccountNumber = null,
        string? exchange = null, string? symbol = null, string? orderStatus = null, string? orderSide = null,
        string? sTime = null, string? eTime = null, int? pageNo = null, int? pageWidth = null,
        CancellationToken ct = default) =>
        GetTradingAsync("fo/v1.2.1/orders/search", ct,
            ("customerNumber", customerNumber), ("accountNumber", accountNumber),
            ("cashAccountNumber", cashAccountNumber), ("exchange", exchange), ("symbol", symbol),
            ("orderStatus", orderStatus), ("orderSide", orderSide), ("sTime", sTime), ("eTime", eTime),
            ("pageNo", pageNo?.ToString()), ("pageWidth", pageWidth?.ToString()));

    public Task<string> GetOpenOrdersAsync(
        string? customerNumber = null, string? accountNumber = null, string? cashAccountNumber = null,
        string? symbol = null, string? exchange = null, string? orderSide = null,
        CancellationToken ct = default) =>
        GetTradingAsync("fo/v1.2.1/orders/open", ct,
            ("customerNumber", customerNumber), ("accountNumber", accountNumber),
            ("cashAccountNumber", cashAccountNumber), ("symbol", symbol),
            ("exchange", exchange), ("orderSide", orderSide));

    // ── Market data ──────────────────────────────────────────────────────────

    public Task<string> GetHistoryAsync(
        string sourceId, string tickerId, string? startDate = null, string? endDate = null,
        int? rows = null, CancellationToken ct = default) =>
        GetMarketDataAsync("history/source/data", ct,
            ("source-id", sourceId), ("ticker-id", tickerId),
            ("start-date", startDate), ("end-date", endDate), ("rows", rows?.ToString()));

    public Task<string> GetIntradayAsync(
        string sourceId, string tickerId, string? startDate = null, string? endDate = null,
        CancellationToken ct = default) =>
        GetMarketDataAsync("intraday/source/data", ct,
            ("source-id", sourceId), ("ticker-id", tickerId), ("start-date", startDate), ("end-date", endDate));

    public Task<string> GetRealtimeAsync(string sourceId, string? filter = null, CancellationToken ct = default) =>
        GetMarketDataAsync("realtime/source/data", ct, ("source-id", sourceId), ("filter", filter));

    public Task<string> SearchSymbolsAsync(
        string keys, string? exchanges = null, int? rows = null, int? page = null,
        CancellationToken ct = default) =>
        GetMarketDataAsync("symbol-search", ct,
            ("keys", keys), ("exchanges", exchanges), ("rows", rows?.ToString()), ("page", page?.ToString()));

    public Task<string> GetTickerDetailsAsync(string keys, CancellationToken ct = default) =>
        GetMarketDataAsync("tickers-all/keys/data", ct, ("keys", keys));

    // ── Plumbing ─────────────────────────────────────────────────────────────

    private async Task<string> SendTradingAsync<TBody>(HttpMethod method, string path, TBody body, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(method, path)
        {
            Content = new StringContent(JsonSerializer.Serialize(body, JsonOpts), Encoding.UTF8, "application/json"),
        };
        return await SendAsync(_trading, req, ct);
    }

    private async Task<string> GetTradingAsync(string path, CancellationToken ct, params (string Key, string? Value)[] query)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, path + BuildQuery(query));
        return await SendAsync(_trading, req, ct);
    }

    private async Task<string> GetMarketDataAsync(string path, CancellationToken ct, params (string Key, string? Value)[] query)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, path + BuildQuery(query));
        return await SendAsync(_marketData, req, ct);
    }

    private async Task<string> SendAsync(HttpClient client, HttpRequestMessage req, CancellationToken ct)
    {
        var token = await _auth.GetAccessTokenAsync(ct);
        req.Headers.Add("Throttle-Key", _options.AppKey);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var resp = await client.SendAsync(req, ct);
        var body = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode)
            throw new HttpRequestException($"GTN request to {req.RequestUri} failed ({(int)resp.StatusCode}): {body}");
        return body;
    }

    private static string BuildQuery(params (string Key, string? Value)[] pairs)
    {
        var parts = pairs
            .Where(p => !string.IsNullOrEmpty(p.Value))
            .Select(p => $"{Uri.EscapeDataString(p.Key)}={Uri.EscapeDataString(p.Value!)}")
            .ToList();
        return parts.Count == 0 ? "" : "?" + string.Join("&", parts);
    }
}
