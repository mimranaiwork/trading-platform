using TradingPlatform.Api.Models;

namespace TradingPlatform.Api.Data;

/// <summary>
/// Storage abstraction. Two implementations exist:
///   - InMemoryTradingRepository (this folder)  -> no external dependencies,
///     used so the API is fully runnable without SQL Server or NuGet access.
///   - Production/EfTradingRepository           -> real EF Core + SQL Server 2022,
///     ready to enable once you restore packages (see csproj comments).
/// Controllers depend only on this interface, so swapping implementations
/// in Program.cs's DI container is the only change needed.
/// </summary>
public interface ITradingRepository
{
    Task<AppUser?> GetUserByUsernameAsync(string username);
    Task<AppUser> CreateUserAsync(string username, string passwordHash, string role = "trader");

    Task<Portfolio?> GetPortfolioByUserIdAsync(Guid userId);
    Task<Portfolio> CreatePortfolioAsync(Guid userId, decimal initialCash);

    Task<List<Position>> GetPositionsAsync(Guid portfolioId);
    Task UpsertPositionAsync(Position position);

    Task<TradeOrder> CreateOrderAsync(TradeOrder order);
    Task<List<TradeOrder>> GetOrdersAsync(Guid portfolioId);
}
