using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using TradingPlatform.Api.Data;
using TradingPlatform.Api.Models;

namespace TradingPlatform.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/portfolio")]
public class PortfolioController : ControllerBase
{
    private readonly ITradingRepository _repo;

    public PortfolioController(ITradingRepository repo) => _repo = repo;

    private Guid CurrentUserId =>
        Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub")
            ?? throw new UnauthorizedAccessException("No user ID in token"));

    [HttpGet]
    public async Task<ActionResult<Portfolio>> GetMyPortfolio()
    {
        var portfolio = await _repo.GetPortfolioByUserIdAsync(CurrentUserId);
        if (portfolio is null) return NotFound(new { error = "No portfolio for this user" });
        return Ok(portfolio);
    }

    [HttpGet("risk")]
    public async Task<ActionResult<RiskMetrics>> GetRiskMetrics()
    {
        var portfolio = await _repo.GetPortfolioByUserIdAsync(CurrentUserId);
        if (portfolio is null) return NotFound();

        var positionsValue = portfolio.Positions.Sum(p => p.Quantity * p.AverageCost);
        var totalValue = portfolio.CashBalance + positionsValue;

        return Ok(new RiskMetrics
        {
            PortfolioValue = totalValue,
            Sharpe = 0.0,
            MaxDrawdownPct = 0.0,
            Beta = 1.0,
            ValueAtRisk95 = (double)totalValue * 0.02,
        });
    }
}
