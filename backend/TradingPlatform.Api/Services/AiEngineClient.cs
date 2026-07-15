using System.Text.Json;
using TradingPlatform.Api.Models;

namespace TradingPlatform.Api.Services;

/// <summary>Talks to the Python FastAPI AI engine (PPO + XGBoost + LSTM ensemble).</summary>
public class AiEngineClient
{
    internal readonly HttpClient _http;

    public AiEngineClient(HttpClient http, IConfiguration config)
    {
        _http = http;
        _http.BaseAddress = new Uri(config["AiEngine:BaseUrl"] ?? "http://localhost:8001");
        _http.Timeout = TimeSpan.FromSeconds(10);
    }

    public async Task<AiSignal?> GetSignalAsync(string ticker, CancellationToken ct = default)
    {
        var resp = await _http.GetAsync($"/signal/{ticker}", ct);
        if (!resp.IsSuccessStatusCode) return null;
        var json = await resp.Content.ReadAsStringAsync(ct);
        return Deserialize(json);
    }

    public async Task<List<AiSignal>> GetAllSignalsAsync(CancellationToken ct = default)
    {
        var resp = await _http.GetAsync("/signals", ct);
        if (!resp.IsSuccessStatusCode) return new List<AiSignal>();
        var json = await resp.Content.ReadAsStringAsync(ct);
        var arr = JsonSerializer.Deserialize<JsonElement>(json);
        var result = new List<AiSignal>();
        foreach (var item in arr.EnumerateArray())
        {
            var signal = Deserialize(item.GetRawText());
            if (signal is not null) result.Add(signal);
        }
        return result;
    }

    public async Task<string> GetCandlesRawAsync(string ticker, int limit = 250, CancellationToken ct = default)
    {
        var resp = await _http.GetAsync($"/candles/{ticker}?limit={limit}", ct);
        resp.EnsureSuccessStatusCode();
        return await resp.Content.ReadAsStringAsync(ct);
    }

    private static AiSignal? Deserialize(string json)
    {
        var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var el = JsonSerializer.Deserialize<JsonElement>(json);

        return new AiSignal
        {
            Ticker = el.GetProperty("ticker").GetString() ?? "",
            CompositeScore = el.GetProperty("composite_score").GetDouble(),
            Label = el.GetProperty("label").GetString() ?? "HOLD",
            Components = el.GetProperty("components").EnumerateObject()
                .ToDictionary(p => p.Name, p => p.Value.GetDouble()),
        };
    }
}