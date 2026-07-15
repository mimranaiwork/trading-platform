using Microsoft.AspNetCore.Mvc;
using TradingPlatform.Api.Models;
using TradingPlatform.Api.Services;

namespace TradingPlatform.Api.Controllers;

[ApiController]
[Route("api/signals")]
public class SignalsController : ControllerBase
{
    private readonly AiEngineClient _aiClient;

    public SignalsController(AiEngineClient aiClient) => _aiClient = aiClient;

    [HttpGet]
    public async Task<ActionResult<List<AiSignal>>> GetAll()
    {
        return Ok(await _aiClient.GetAllSignalsAsync());
    }

    [HttpGet("{ticker}")]
    public async Task<ActionResult<AiSignal>> GetOne(string ticker)
    {
        var signal = await _aiClient.GetSignalAsync(ticker);
        if (signal is null) return NotFound(new { error = $"No signal for {ticker}" });
        return Ok(signal);
    }

    [HttpGet("search/{ticker}")]
    public async Task<ActionResult> Search(string ticker)
    {
        try
        {
            var resp = await _aiClient._http.GetAsync($"/search/{ticker.ToUpperInvariant()}");
            var json = await resp.Content.ReadAsStringAsync();
            return Content(json, "application/json");
        }
        catch (Exception ex)
        {
            return StatusCode(503, new { error = ex.Message });
        }
    }
}