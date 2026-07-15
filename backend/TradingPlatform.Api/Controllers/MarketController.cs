using Microsoft.AspNetCore.Mvc;
using TradingPlatform.Api.Services;

namespace TradingPlatform.Api.Controllers;

[ApiController]
[Route("api/market")]
public class MarketController : ControllerBase
{
    private readonly AiEngineClient _aiClient;

    public MarketController(AiEngineClient aiClient) => _aiClient = aiClient;

    [HttpGet("candles/{ticker}")]
    public async Task<ContentResult> GetCandles(string ticker, [FromQuery] int limit = 250)
    {
        var json = await _aiClient.GetCandlesRawAsync(ticker, limit);
        return Content(json, "application/json");
    }
}
