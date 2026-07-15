using Microsoft.AspNetCore.SignalR;

namespace TradingPlatform.Api.Hubs;

/// <summary>
/// Real-time channel for price ticks and AI signals. The web/mobile clients
/// connect here (e.g. /hubs/market) and receive "PriceUpdate" and
/// "SignalUpdate" events pushed by MarketDataBroadcaster.
/// </summary>
public class MarketDataHub : Hub
{
    public async Task Subscribe(string ticker)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, ticker.ToUpperInvariant());
    }

    public async Task Unsubscribe(string ticker)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, ticker.ToUpperInvariant());
    }
}
