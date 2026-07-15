using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using TradingPlatform.Api.Data;
using TradingPlatform.Api.Models;

namespace TradingPlatform.Api.Controllers;

public record PlaceOrderRequest(string Ticker, string Side, decimal Quantity, decimal? LimitPrice);

[Authorize]
[ApiController]
[Route("api/orders")]
public class OrdersController : ControllerBase
{
    private readonly ITradingRepository _repo;

    public OrdersController(ITradingRepository repo) => _repo = repo;

    private Guid CurrentUserId =>
        Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub")
            ?? throw new UnauthorizedAccessException("No user ID in token"));

    [HttpPost]
    public async Task<ActionResult<TradeOrder>> PlaceOrder(PlaceOrderRequest req)
    {
        var portfolio = await _repo.GetPortfolioByUserIdAsync(CurrentUserId);
        if (portfolio is null) return NotFound(new { error = "No portfolio for this user" });

        if (req.Side is not ("BUY" or "SELL"))
            return BadRequest(new { error = "Side must be BUY or SELL" });

        var order = new TradeOrder
        {
            PortfolioId = portfolio.Id,
            Ticker      = req.Ticker.ToUpperInvariant(),
            Side        = req.Side,
            Quantity    = req.Quantity,
            LimitPrice  = req.LimitPrice,
            Status      = "PENDING",
        };

        await _repo.CreateOrderAsync(order);
        return Ok(order);
    }

    [HttpGet]
    public async Task<ActionResult<List<TradeOrder>>> GetMyOrders()
    {
        var portfolio = await _repo.GetPortfolioByUserIdAsync(CurrentUserId);
        if (portfolio is null) return Ok(new List<TradeOrder>());
        return Ok(await _repo.GetOrdersAsync(portfolio.Id));
    }
}
