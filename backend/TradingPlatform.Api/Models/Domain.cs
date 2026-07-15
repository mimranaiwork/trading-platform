namespace TradingPlatform.Api.Models;

public class AppUser
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Username { get; set; } = "";
    public string PasswordHash { get; set; } = "";   // HMAC-SHA256, see Auth/PasswordHasher.cs
    public string Role { get; set; } = "trader";       // trader | admin
}

public class Portfolio
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public decimal CashBalance { get; set; }
    public List<Position> Positions { get; set; } = new();
}

public class Position
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PortfolioId { get; set; }
    public string Ticker { get; set; } = "";
    public decimal Quantity { get; set; }
    public decimal AverageCost { get; set; }
}

public class TradeOrder
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PortfolioId { get; set; }
    public string Ticker { get; set; } = "";
    public string Side { get; set; } = "BUY";          // BUY | SELL
    public decimal Quantity { get; set; }
    public decimal? LimitPrice { get; set; }
    public string Status { get; set; } = "PENDING";    // PENDING | FILLED | CANCELLED
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>Mirrors the JSON shape returned by the Python AI engine's /signal endpoints.</summary>
public class AiSignal
{
    public string Ticker { get; set; } = "";
    public double CompositeScore { get; set; }
    public string Label { get; set; } = "HOLD";        // BUY | SELL | HOLD
    public Dictionary<string, double> Components { get; set; } = new();
}

/// <summary>Risk metrics for the Portfolio & Risk dashboard.</summary>
public class RiskMetrics
{
    public decimal PortfolioValue { get; set; }
    public double Sharpe { get; set; }
    public double MaxDrawdownPct { get; set; }
    public double Beta { get; set; }
    public double ValueAtRisk95 { get; set; }
}
