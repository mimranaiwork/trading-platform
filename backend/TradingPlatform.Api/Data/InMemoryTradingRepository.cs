using System.Collections.Concurrent;
using TradingPlatform.Api.Models;

namespace TradingPlatform.Api.Data;

/// <summary>
/// Thread-safe in-memory store. Functionally complete for development and
/// for running this API without SQL Server / NuGet access. Swap for
/// Production/EfTradingRepository in Program.cs once you have a real DB.
/// </summary>
public class InMemoryTradingRepository : ITradingRepository
{
    private readonly ConcurrentDictionary<string, AppUser> _usersByName = new();
    private readonly ConcurrentDictionary<Guid, Portfolio> _portfolios = new();
    private readonly ConcurrentDictionary<Guid, List<TradeOrder>> _orders = new();

    public Task<AppUser?> GetUserByUsernameAsync(string username)
    {
        _usersByName.TryGetValue(username, out var user);
        return Task.FromResult(user);
    }

    public Task<AppUser> CreateUserAsync(string username, string passwordHash, string role = "trader")
    {
        var user = new AppUser { Username = username, PasswordHash = passwordHash, Role = role };
        _usersByName[username] = user;
        return Task.FromResult(user);
    }

    public Task<Portfolio?> GetPortfolioByUserIdAsync(Guid userId)
    {
        var portfolio = _portfolios.Values.FirstOrDefault(p => p.UserId == userId);
        return Task.FromResult(portfolio);
    }

    public Task<Portfolio> CreatePortfolioAsync(Guid userId, decimal initialCash)
    {
        var portfolio = new Portfolio { UserId = userId, CashBalance = initialCash };
        _portfolios[portfolio.Id] = portfolio;
        return Task.FromResult(portfolio);
    }

    public Task<List<Position>> GetPositionsAsync(Guid portfolioId)
    {
        if (_portfolios.TryGetValue(portfolioId, out var portfolio))
            return Task.FromResult(portfolio.Positions);
        return Task.FromResult(new List<Position>());
    }

    public Task UpsertPositionAsync(Position position)
    {
        if (_portfolios.TryGetValue(position.PortfolioId, out var portfolio))
        {
            var existing = portfolio.Positions.FirstOrDefault(p => p.Ticker == position.Ticker);
            if (existing is not null)
                portfolio.Positions.Remove(existing);
            portfolio.Positions.Add(position);
        }
        return Task.CompletedTask;
    }

    public Task<TradeOrder> CreateOrderAsync(TradeOrder order)
    {
        _orders.AddOrUpdate(
            order.PortfolioId,
            new List<TradeOrder> { order },
            (_, list) => { list.Add(order); return list; });
        return Task.FromResult(order);
    }

    public Task<List<TradeOrder>> GetOrdersAsync(Guid portfolioId)
    {
        _orders.TryGetValue(portfolioId, out var list);
        return Task.FromResult(list ?? new List<TradeOrder>());
    }
}
