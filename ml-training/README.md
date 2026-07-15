# PPO Trading Agent — Training Environment

This is the RL piece of your AI/ML Engine layer (the "PPO" in
"ML (XGBoost+LSTM) + RL (PPO) ensemble"). It trains a reinforcement-learning
agent to allocate a portfolio across a basket of NASDAQ tickers.

## Why a custom env instead of vendoring FinRL-Meta directly

The official `finrl` / `FinRL-Meta` packages are great references but pull in
a fairly fragile dependency chain (old `gym` pins, `alpaca_trade_api`,
`wrds`, etc.) that breaks easily on current Python. This project re-implements
the same core idea — a Gym-style multi-stock portfolio environment trained
with PPO — as a small, dependency-light module that plugs directly into
`stable-baselines3` (actively maintained, gymnasium-native). The design
(state = cash + holdings + prices + indicators, continuous per-ticker
action, reward = portfolio value delta) follows the same pattern FinRL-Meta
uses, so the concepts and any FinRL tutorials you've seen transfer directly.

## Files

| File | Purpose |
|---|---|
| `config.py` | Tickers, date ranges, indicator list, PPO hyperparameters |
| `data_loader.py` | Pulls OHLCV data — yfinance (dev), Polygon.io (production), or CSV |
| `generate_sample_data.py` | Makes synthetic OHLCV data so you can run everything offline, no API key needed |
| `indicators.py` | Adds SMA/RSI/MACD/Bollinger Bands — same indicators as the dashboard chart overlays |
| `trading_env.py` | The `PortfolioTradingEnv` gymnasium environment |
| `train_ppo.py` | Trains the PPO agent and saves the model |
| `evaluate.py` | Backtests the trained agent, reports Sharpe/drawdown, plots equity curve |

## Quickstart (no API keys needed)

```bash
pip install -r requirements.txt --break-system-packages   # drop the flag if not using a system-managed Python

python generate_sample_data.py          # creates data/sample_ohlcv.csv
python train_ppo.py --source sample --timesteps 50000
python evaluate.py --source sample
```

This has already been run once in this environment — `data/sample_ohlcv.csv`,
`models/ppo_trading_agent.zip`, and `results/equity_curve.png` are included so
you can inspect output immediately without re-running anything.

**Important:** `sample_ohlcv.csv` is synthetic random-walk data, used only to
prove the pipeline runs correctly end-to-end (data → indicators → env →
training → backtest). It is not real market data — don't draw any
conclusions about strategy performance from it.

## Switching to real data

**Local machine with internet (free, good for development):**
```bash
python train_ppo.py --source yfinance --timesteps 200000
python evaluate.py --source yfinance
```

**Production (Polygon.io):**
```bash
export POLYGON_API_KEY=your_key_here
python train_ppo.py --source polygon --timesteps 200000
python evaluate.py --source polygon
```
`data_loader.load_from_polygon()` already targets Polygon's aggregates
endpoint and returns the same schema as the other sources — nothing else
in the pipeline needs to change.

## Next steps to wire this into the rest of the platform

1. **Serve the trained model.** Wrap `PPO.load("models/ppo_trading_agent.zip")`
   in a FastAPI endpoint (e.g. `POST /signal` taking current prices/indicators,
   returning per-ticker buy/sell/hold weights). This is the natural next
   piece of your Python AI/ML Engine layer.
2. **Combine with XGBoost + LSTM.** The spec calls for an *ensemble* — the
   simplest approach is to have each model output a score per ticker, then
   average or vote across all three before sending a final signal to the
   .NET backend over SignalR.
3. **Swap in your full ticker universe** in `config.py` once you've settled
   on a final watchlist.
4. **Retrain on a rolling schedule** (e.g. monthly) once live trading data
   accumulates — this is standard practice for RL trading agents since
   market regimes shift over time.
