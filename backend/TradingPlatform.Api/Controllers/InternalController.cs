using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using TradingPlatform.Api.Hubs;
using TradingPlatform.Api.Services;

namespace TradingPlatform.Api.Controllers;

/// <summary>
/// Internal webhook the Python AI engine calls after each Alpaca bar event.
/// Fetches fresh signals from the AI engine and broadcasts them over SignalR
/// to all connected dashboard clients — true tick-event-driven updates.
/// This route is internal-only; block it at the reverse proxy (nginx/APIM)
/// in production so it's never reachable from the public internet.
/// </summary>
[ApiController]
[Route("api/internal")]
public class InternalController : ControllerBase
{
    private readonly AiEngineClient _aiClient;
    private readonly IHubContext<MarketDataHub> _hub;
    private readonly ILogger<InternalController> _logger;

    public InternalController(
        AiEngineClient aiClient,
        IHubContext<MarketDataHub> hub,
        ILogger<InternalController> logger)
    {
        _aiClient = aiClient;
        _hub = hub;
        _logger = logger;
    }

    [HttpPost("signal-refresh")]
    public async Task<IActionResult> SignalRefresh()
    {
        // Only accept calls from localhost (the Python AI engine)
        var remoteIp = HttpContext.Connection.RemoteIpAddress?.ToString();
        if (remoteIp is not ("::1" or "127.0.0.1"))
        {
            _logger.LogWarning("Blocked signal-refresh call from {Ip}", remoteIp);
            return Forbid();
        }

        try
        {
            var signals = await _aiClient.GetAllSignalsAsync();
            foreach (var signal in signals)
                await _hub.Clients.Group(signal.Ticker).SendAsync("SignalUpdate", signal);

            _logger.LogInformation("Tick-driven broadcast: {Count} signals pushed", signals.Count);
            return Ok(new { broadcast = signals.Count });
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Signal refresh failed: {Message}", ex.Message);
            return StatusCode(503, new { error = "AI engine unavailable" });
        }
    }
}
