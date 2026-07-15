using Microsoft.AspNetCore.SignalR;
using TradingPlatform.Api.Hubs;
using TradingPlatform.Api.Services;

namespace TradingPlatform.Api.BackgroundServices;

/// <summary>
/// Polls the AI engine on an interval and pushes fresh signals to all
/// connected SignalR clients. In production this would instead be driven
/// by your real-time market data feed's tick events rather than a timer.
/// </summary>
public class SignalBroadcastService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IHubContext<MarketDataHub> _hub;
    private readonly ILogger<SignalBroadcastService> _logger;
    // 60-second fallback when Alpaca streaming is off (sample/dev mode).
    // In production with DATA_SOURCE=alpaca the Python engine fires
    // /api/internal/signal-refresh on every tick, making this rarely used.
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(60);

    public SignalBroadcastService(
        IServiceScopeFactory scopeFactory,
        IHubContext<MarketDataHub> hub,
        ILogger<SignalBroadcastService> logger)
    {
        _scopeFactory = scopeFactory;
        _hub = hub;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var aiClient = scope.ServiceProvider.GetRequiredService<AiEngineClient>();
                var signals = await aiClient.GetAllSignalsAsync(stoppingToken);

                foreach (var signal in signals)
                {
                    await _hub.Clients.Group(signal.Ticker).SendAsync(
                        "SignalUpdate", signal, stoppingToken);
                }

                if (signals.Count > 0)
                    _logger.LogInformation("Broadcast {Count} AI signals", signals.Count);
            }
            catch (Exception ex)
            {
                _logger.LogWarning("Signal broadcast failed: {Message}", ex.Message);
            }

            await Task.Delay(PollInterval, stoppingToken);
        }
    }
}
