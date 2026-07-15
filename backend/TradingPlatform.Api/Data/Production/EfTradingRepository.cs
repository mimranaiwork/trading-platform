#if PRODUCTION_DB
using Microsoft.EntityFrameworkCore;
using TradingPlatform.Api.Models;

namespace TradingPlatform.Api.Data.Production;

// ── DbContext ────────────────────────────────────────────────────────────────
public class TradingDbContext : DbContext
{
    public TradingDbContext(DbContextOptions<TradingDbContext> options) : base(options) { }

    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<Portfolio> Portfolios => Set<Portfolio>();
    public DbSet<Position> Positions => Set<Position>();
    public DbSet<TradeOrder> Orders => Set<TradeOrder>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AppUser>().HasIndex(u => u.Username).IsUnique();

        modelBuilder.Entity<Portfolio>()
            .HasMany(p => p.Positions)
            .WithOne()
            .HasForeignKey(pos => pos.PortfolioId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Position>()
            .Property(p => p.Quantity).HasColumnType("decimal(18,4)");
        modelBuilder.Entity<Position>()
            .Property(p => p.AverageCost).HasColumnType("decimal(18,4)");

        modelBuilder.Entity<TradeOrder>()
            .Property(o => o.Quantity).HasColumnType("decimal(18,4)");
        modelBuilder.Entity<TradeOrder>()
            .Property(o => o.LimitPrice).HasColumnType("decimal(18,4)");
    }
}

// ── Repository ────────────────────────────────────────────────────────────────
public class EfTradingRepository : ITradingRepository
{
    private readonly TradingDbContext _db;
    public EfTradingRepository(TradingDbContext db) => _db = db;

    public async Task<AppUser?> GetUserByUsernameAsync(string username) =>
        await _db.Users.FirstOrDefaultAsync(u => u.Username == username);

    public async Task<AppUser> CreateUserAsync(string username, string passwordHash, string role = "trader")
    {
        var user = new AppUser { Username = username, PasswordHash = passwordHash, Role = role };
        _db.Users.Add(user);
        await _db.SaveChangesAsync();
        return user;
    }

    public async Task<Portfolio?> GetPortfolioByUserIdAsync(Guid userId) =>
        await _db.Portfolios.Include(p => p.Positions)
                             .FirstOrDefaultAsync(p => p.UserId == userId);

    public async Task<Portfolio> CreatePortfolioAsync(Guid userId, decimal initialCash)
    {
        var portfolio = new Portfolio { UserId = userId, CashBalance = initialCash };
        _db.Portfolios.Add(portfolio);
        await _db.SaveChangesAsync();
        return portfolio;
    }

    public async Task<List<Position>> GetPositionsAsync(Guid portfolioId) =>
        await _db.Positions.Where(p => p.PortfolioId == portfolioId).ToListAsync();

    public async Task UpsertPositionAsync(Position position)
    {
        var existing = await _db.Positions.FirstOrDefaultAsync(
            p => p.PortfolioId == position.PortfolioId && p.Ticker == position.Ticker);
        if (existing is null)
            _db.Positions.Add(position);
        else
        {
            existing.Quantity = position.Quantity;
            existing.AverageCost = position.AverageCost;
        }
        await _db.SaveChangesAsync();
    }

    public async Task<TradeOrder> CreateOrderAsync(TradeOrder order)
    {
        _db.Orders.Add(order);
        await _db.SaveChangesAsync();
        return order;
    }

    public async Task<List<TradeOrder>> GetOrdersAsync(Guid portfolioId) =>
        await _db.Orders.Where(o => o.PortfolioId == portfolioId)
                        .OrderByDescending(o => o.CreatedAt)
                        .ToListAsync();
}

#endif
