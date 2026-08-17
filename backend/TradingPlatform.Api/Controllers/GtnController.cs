using Microsoft.AspNetCore.Mvc;
using TradingPlatform.Api.Models;
using TradingPlatform.Api.Services.Gtn;

namespace TradingPlatform.Api.Controllers;

/// <summary>Proxies the GTN (Global Trading Network) sandbox API used by Al Jazira Capital.</summary>
[ApiController]
[Route("api/gtn")]
public class GtnController : ControllerBase
{
    private readonly GtnClient _gtn;
    private readonly GtnAuthService _auth;

    public GtnController(GtnClient gtn, GtnAuthService auth)
    {
        _gtn = gtn;
        _auth = auth;
    }

    /// <summary>Confirms the sandbox credentials work by fetching (or reusing) an access token.</summary>
    [HttpGet("ping")]
    public async Task<IActionResult> Ping(CancellationToken ct)
    {
        try
        {
            await _auth.GetAccessTokenAsync(ct);
            return Ok(new { connected = true });
        }
        catch (Exception ex)
        {
            return StatusCode(502, new { connected = false, error = ex.Message });
        }
    }

    // ── Market data ──────────────────────────────────────────────────────────

    [HttpGet("market-data/history")]
    public async Task<ContentResult> GetHistory(
        [FromQuery] string sourceId, [FromQuery] string tickerId,
        [FromQuery] string? startDate, [FromQuery] string? endDate, [FromQuery] int? rows, CancellationToken ct)
        => Json(await _gtn.GetHistoryAsync(sourceId, tickerId, startDate, endDate, rows, ct));

    [HttpGet("market-data/intraday")]
    public async Task<ContentResult> GetIntraday(
        [FromQuery] string sourceId, [FromQuery] string tickerId,
        [FromQuery] string? startDate, [FromQuery] string? endDate, CancellationToken ct)
        => Json(await _gtn.GetIntradayAsync(sourceId, tickerId, startDate, endDate, ct));

    [HttpGet("market-data/realtime")]
    public async Task<ContentResult> GetRealtime(
        [FromQuery] string sourceId, [FromQuery] string? filter, CancellationToken ct)
        => Json(await _gtn.GetRealtimeAsync(sourceId, filter, ct));

    [HttpGet("market-data/symbol-search")]
    public async Task<ContentResult> SearchSymbols(
        [FromQuery] string keys, [FromQuery] string? exchanges,
        [FromQuery] int? rows, [FromQuery] int? page, CancellationToken ct)
        => Json(await _gtn.SearchSymbolsAsync(keys, exchanges, rows, page, ct));

    [HttpGet("market-data/tickers")]
    public async Task<ContentResult> GetTickerDetails([FromQuery] string keys, CancellationToken ct)
        => Json(await _gtn.GetTickerDetailsAsync(keys, ct));

    // ── Trading ──────────────────────────────────────────────────────────────

    [HttpPost("orders")]
    public async Task<ContentResult> CreateOrder([FromBody] GtnCreateOrderRequest req, CancellationToken ct)
        => Json(await _gtn.CreateOrderAsync(req, ct));

    [HttpPatch("orders/amend")]
    public async Task<ContentResult> AmendOrder([FromBody] GtnAmendOrderRequest req, CancellationToken ct)
        => Json(await _gtn.AmendOrderAsync(req, ct));

    [HttpPost("orders/cancel")]
    public async Task<ContentResult> CancelOrder([FromBody] GtnCancelOrderRequest req, CancellationToken ct)
        => Json(await _gtn.CancelOrderAsync(req, ct));

    [HttpPost("orders/charges")]
    public async Task<ContentResult> EstimateCharges([FromBody] GtnOrderChargesRequest req, CancellationToken ct)
        => Json(await _gtn.EstimateChargesAsync(req, ct));

    [HttpGet("orders/lookup")]
    public async Task<ContentResult> GetOrder(
        [FromQuery] string? orderId, [FromQuery] string? orderReferenceId,
        [FromQuery] string? externalOrderId, [FromQuery] string? securityType, CancellationToken ct)
        => Json(await _gtn.GetOrderAsync(orderId, orderReferenceId, externalOrderId, securityType, ct));

    [HttpGet("orders/search")]
    public async Task<ContentResult> SearchOrders(
        [FromQuery] string? customerNumber, [FromQuery] string? accountNumber,
        [FromQuery] string? cashAccountNumber, [FromQuery] string? exchange, [FromQuery] string? symbol,
        [FromQuery] string? orderStatus, [FromQuery] string? orderSide,
        [FromQuery] string? sTime, [FromQuery] string? eTime,
        [FromQuery] int? pageNo, [FromQuery] int? pageWidth, CancellationToken ct)
        => Json(await _gtn.SearchOrdersAsync(customerNumber, accountNumber, cashAccountNumber, exchange, symbol,
            orderStatus, orderSide, sTime, eTime, pageNo, pageWidth, ct));

    [HttpGet("orders/open")]
    public async Task<ContentResult> GetOpenOrders(
        [FromQuery] string? customerNumber, [FromQuery] string? accountNumber,
        [FromQuery] string? cashAccountNumber, [FromQuery] string? symbol,
        [FromQuery] string? exchange, [FromQuery] string? orderSide, CancellationToken ct)
        => Json(await _gtn.GetOpenOrdersAsync(customerNumber, accountNumber, cashAccountNumber, symbol, exchange, orderSide, ct));

    private ContentResult Json(string raw) => Content(raw, "application/json");
}
