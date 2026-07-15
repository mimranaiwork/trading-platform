# Institutional Trading Platform — Working Foundation
# Paper Account PA3WCUF5958D
# 59d9b432-a19d-4fbf-b27d-7195f35e464a recovery key alpaca
# https://paper-api.alpaca.markets/v2
# PKUX6VTKYLL76F3Q3A7C6X4OWU key
# secret CRbd6HZgevJteRaDM1uDwTCTmM3UoXkABdYqtUjkriMo
# export ALPACA_API_KEY=PKUX6VTKYLL76F3Q3A7C6X4OWU
# export ALPACA_SECRET_KEY=yCRbd6HZgevJteRaDM1uDwTCTmM3UoXkABdYqtUjkriMo
This is a real, end-to-end-verified foundation for the platform described in
the spec: a Bloomberg-Terminal-inspired trading system with an AI/ML signal
engine, a .NET backend, and a React dashboard. It is **not** the full
feature set (no Level 2 depth, options Greeks, sector heatmaps, or mobile
apps yet) — it's the architectural skeleton, fully wired and running, that
those features get built on top of.

Every layer below was actually started, hit with real requests, and
screenshotted/logged — not just generated and assumed to work. Bugs that
turned up along the way (and the fixes) are noted inline so you know what
to watch for.

## Architecture

```
┌─────────────────┐      ┌──────────────────┐      ┌─────────────────────┐
│  React Dashboard │◄────►│   .NET 8 API     │◄────►│  Python AI Engine   │
│  (Vite, :5173)   │ REST │   (:5080)        │ REST │  (FastAPI, :8001)   │
│  + SignalR client│◄────►│  + SignalR Hub   │      │  PPO + XGBoost+LSTM │
└──────────────────┘  WS  └──────────────────┘      └─────────────────────┘
                                   │
                                   ▼
                          In-memory repository
                          (swap for EF Core + SQL
                           Server in production —
                           see backend/.../Data/Production)
```

## What's in each folder

| Folder | What it is |
|---|---|
| `ml-training/` | PPO (RL), XGBoost, and LSTM models — training scripts, synthetic data generator, and an ensemble that combines all three into one signal |
| `ai-engine/` | FastAPI service that loads the trained models and serves `/signal`, `/signals`, `/candles/{ticker}` |
| `backend/TradingPlatform.Api/` | .NET 8 Web API — JWT auth, portfolio/orders, SignalR hub, proxies the AI engine |
| `frontend/trading-dashboard/` | React 18 + Vite + Tailwind + Redux dashboard — login, candlestick chart with MA/BB overlays, AI signal panel, watchlist, portfolio bar |

## Running it locally

You need Python 3.10+, .NET 8 SDK, and Node 18+.

**1. AI engine (start first — the backend calls it on every signal request):**
```bash
cd ml-training
pip install -r requirements.txt
python generate_sample_data.py      # only needed once
python train_ppo.py --source sample --timesteps 50000
python xgboost_model.py
python lstm_model.py

cd ../ai-engine
pip install fastapi "uvicorn[standard]"
uvicorn main:app --host 0.0.0.0 --port 8001
```

**2. Backend:**
```bash
cd backend/TradingPlatform.Api
dotnet run --urls http://0.0.0.0:5080
```
This uses an in-memory data store by default (no SQL Server needed to run
it). See "Going to production" below for swapping in real persistence.

**3. Frontend:**
```bash
cd frontend/trading-dashboard
npm install
npm run dev
```
Open http://localhost:5173, register an account, and you're in.

## What was actually verified (not just written)

- **AI engine**: trained all three models on synthetic data, started the
  FastAPI service, hit `/signal/AAPL` and `/signals` and got back real
  ensemble scores. Caught and fixed a dtype bug in the XGBoost prediction
  path along the way (mixed-type pandas Series → object dtype → XGBoost
  rejection).
- **Backend**: built with `dotnet build`, ran it, and exercised the full
  flow with curl — register → JWT issued → 401 without a token →
  authenticated portfolio fetch → place order → fetch orders → signal
  proxy from the AI engine → SignalR negotiate handshake.
- **Frontend**: built with `npm run build`, then actually rendered it in a
  headless browser (Puppeteer) end-to-end: registered a user, logged in,
  loaded the dashboard, and confirmed the chart, AI signal panel, and
  watchlist all populate with live data from the real backend chain.
  Caught and fixed two real bugs this way: `lightweight-charts` v5 removed
  `addCandlestickSeries`/`addLineSeries` in favor of `addSeries(Type, opts)`
  (a silent runtime failure — the build succeeds either way since this is
  plain JS), and a noisy-but-harmless React 18 StrictMode dev artifact in
  the SignalR connection lifecycle.

## Going to production

A few things are intentionally simplified for this environment and are
flagged in the code with what to change:

1. **Database**: swap `InMemoryTradingRepository` for the EF Core + SQL
   Server implementation already written in
   `backend/TradingPlatform.Api/Data/Production/EfTradingRepository.cs`.
   It's gated behind a `#if PRODUCTION_EFCORE` so it doesn't need NuGet
   access to sit in the repo; uncomment the package references in the
   `.csproj`, restore, and flip the DI registration in `Program.cs`.
2. **JWT**: the included `JwtTokenService` is a real, working HMAC-SHA256
   implementation using only the .NET base class library (no NuGet
   needed). For production you'll likely want the official
   `Microsoft.AspNetCore.Authentication.JwtBearer` middleware for things
   like refresh tokens and OIDC — the token format is compatible.
3. **Market data**: `ml-training/data_loader.py` already has a Polygon.io
   adapter stubbed in (`load_from_polygon`) — set `POLYGON_API_KEY` and
   pass `--source polygon` to the training scripts once you're off
   synthetic data.
4. **Real-time trigger**: `SignalBroadcastService` currently polls the AI
   engine every 15s on a timer. In production, drive it from your real
   market-data feed's tick events instead.

## Suggested next slice

The biggest gap right now is real persistence (SQL Server) and a real
market-data feed — everything else (auth, the AI ensemble, the chart,
real-time push) is wired and working against synthetic/in-memory stand-ins.
That's probably the next thing worth tackling.
