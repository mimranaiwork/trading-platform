"""
AI/ML Engine service (Python FastAPI).

Two data modes, selected by DATA_SOURCE env var:
  sample  (default) -> synthetic CSV, works offline, no API keys
  alpaca            -> live Alpaca IEX feed; set ALPACA_API_KEY + ALPACA_SECRET_KEY

Run (dev):
    uvicorn main:app --host 0.0.0.0 --port 8001 --reload

Run (production with Alpaca live data):
    DATA_SOURCE=alpaca ALPACA_API_KEY=... ALPACA_SECRET_KEY=... \
    OMP_NUM_THREADS=1 KMP_DUPLICATE_LIB_OK=TRUE \
    uvicorn main:app --host 0.0.0.0 --port 8001 --workers 1

Endpoints:
  GET  /health
  GET  /signal/{ticker}     single-ticker ensemble signal
  GET  /signals             all tickers
  GET  /candles/{ticker}    OHLCV + indicator history for the chart
  POST /webhook/bar         internal hook the Alpaca streamer calls per tick
"""

import asyncio
import logging
import os
import sys
from contextlib import asynccontextmanager

import numpy as np
import pandas as pd
from fastapi import FastAPI, HTTPException, BackgroundTasks
from fastapi.middleware.cors import CORSMiddleware
from pydantic import BaseModel

ML_TRAINING_DIR = os.path.join(os.path.dirname(__file__), "..", "ml-training")
sys.path.append(ML_TRAINING_DIR)

from indicators import add_technical_indicators           # noqa: E402
from trading_env import PortfolioTradingEnv                # noqa: E402
from ensemble import EnsembleSignalEngine                  # noqa: E402
from lstm_model import LOOKBACK                             # noqa: E402

logger = logging.getLogger("ai-engine")
logging.basicConfig(level=logging.INFO)

DATA_SOURCE = os.environ.get("DATA_SOURCE", "sample")
state: dict = {}
_stream_task: asyncio.Task | None = None

# ── Shared helpers ─────────────────────────────────────────────────────────

def _build_env_and_obs(df: pd.DataFrame, tickers: list[str]):
    env = PortfolioTradingEnv(df=df, tickers=tickers)
    env.day = env.T - 1
    env.cash = env.initial_amount
    env.holdings = np.zeros(env.n)
    return env, env._get_obs()


def _load_sample_df() -> tuple[pd.DataFrame, list[str]]:
    data_path = os.path.join(ML_TRAINING_DIR, "data", "sample_ohlcv.csv")
    df = pd.read_csv(data_path, parse_dates=["date"])
    df = add_technical_indicators(df)
    return df, sorted(df["tic"].unique())


async def _refresh_from_alpaca():
    """
    Fetch the latest complete bars from Alpaca, recompute indicators for
    each ticker's full history, and refresh the observation vector.
    Called once at startup and then on each live bar event.
    """
    from alpaca_data import load_from_alpaca, get_latest_bars
    from config import NASDAQ_TICKERS, TRAIN_START

    today = pd.Timestamp.now(tz="UTC").strftime("%Y-%m-%d")
    logger.info("Alpaca: refreshing historical bars up to %s", today)
    df = load_from_alpaca(NASDAQ_TICKERS, start=TRAIN_START, end=today)
    df = add_technical_indicators(df)
    tickers = sorted(df["tic"].unique())
    _, obs = _build_env_and_obs(df, tickers)
    state["df"] = df
    state["tickers"] = tickers
    state["obs"] = obs
    logger.info("Alpaca: refreshed %d rows for %d tickers", len(df), len(tickers))


# ── Lifespan ──────────────────────────────────────────────────────────────

@asynccontextmanager
async def lifespan(app: FastAPI):
    global _stream_task
    model_dir = os.path.join(ML_TRAINING_DIR, "models")

    if DATA_SOURCE == "alpaca":
        logger.info("Starting in ALPACA live-data mode")
        await _refresh_from_alpaca()
    else:
        logger.info("Starting in SAMPLE (offline) mode")
        df, tickers = _load_sample_df()
        _, obs = _build_env_and_obs(df, tickers)
        state["df"] = df
        state["tickers"] = tickers
        state["obs"] = obs

    state["engine"] = EnsembleSignalEngine(model_dir=model_dir)

    # Start the live Alpaca bar stream as a background task
    if DATA_SOURCE == "alpaca":
        from alpaca_data import AlpacaTickStreamer

        async def on_bar(ticker: str, bar: dict):
            """Called by Alpaca SDK on every incoming 1-min bar."""
            logger.debug("Tick: %s close=%s", ticker, bar["close"])
            # Re-score this ticker's signal and push to .NET via internal webhook
            await _refresh_from_alpaca()
            # Notify .NET to push signals downstream — fire and forget
            import httpx
            dotnet_url = os.environ.get("DOTNET_API_URL", "http://localhost:5080")
            try:
                async with httpx.AsyncClient(timeout=5) as client:
                    await client.post(f"{dotnet_url}/api/internal/signal-refresh")
            except Exception as exc:
                logger.warning("Could not notify .NET backend: %s", exc)

        streamer = AlpacaTickStreamer(state["tickers"], on_bar=on_bar)
        _stream_task = asyncio.create_task(streamer.start())
        logger.info("Alpaca live bar stream started for %s", state["tickers"])

    logger.info("AI engine ready. Tickers: %s", state.get("tickers"))
    yield

    if _stream_task:
        _stream_task.cancel()
    state.clear()


# ── App ───────────────────────────────────────────────────────────────────

app = FastAPI(title="Trading Platform AI Engine", version="1.0.0", lifespan=lifespan)

app.add_middleware(
    CORSMiddleware,
    allow_origins=["*"],
    allow_methods=["*"],
    allow_headers=["*"],
)


# ── Models ────────────────────────────────────────────────────────────────

class SignalResponse(BaseModel):
    ticker: str
    composite_score: float
    label: str
    components: dict


class Candle(BaseModel):
    date: str
    open: float; high: float; low: float; close: float; volume: float
    sma_10: float; sma_50: float; rsi_14: float
    macd: float; macd_signal: float; bb_upper: float; bb_lower: float


# ── Helpers ───────────────────────────────────────────────────────────────

def _compute_signal(ticker: str) -> dict:
    if ticker not in state["tickers"]:
        raise HTTPException(status_code=404, detail=f"Unknown ticker '{ticker}'")

    ppo_action = state["engine"]._ppo_weights(state["obs"])
    idx = state["tickers"].index(ticker)
    tic_df = state["df"][state["df"]["tic"] == ticker].sort_values("date")
    return state["engine"].get_signal(
        ticker, tic_df.iloc[-1], tic_df.iloc[-LOOKBACK:], ppo_action[idx]
    )


# ── Endpoints ─────────────────────────────────────────────────────────────

@app.get("/health")
def health():
    return {
        "status": "ok",
        "data_source": DATA_SOURCE,
        "tickers": state.get("tickers", []),
        "last_date": str(state["df"]["date"].max()) if "df" in state else None,
    }


@app.get("/signal/{ticker}", response_model=SignalResponse)
def get_signal(ticker: str):
    return _compute_signal(ticker.upper())


@app.get("/signals", response_model=list[SignalResponse])
def get_all_signals():
    return [_compute_signal(t) for t in state["tickers"]]


@app.get("/candles/{ticker}", response_model=list[Candle])
def get_candles(ticker: str, limit: int = 250):
    ticker = ticker.upper()
    if ticker not in state["tickers"]:
        raise HTTPException(status_code=404, detail=f"Unknown ticker '{ticker}'")
    tic_df = state["df"][state["df"]["tic"] == ticker].sort_values("date").tail(limit)
    return tic_df.assign(date=tic_df["date"].dt.strftime("%Y-%m-%d")).to_dict(orient="records")


# ── On-demand ticker search ───────────────────────────────────────────────────

class SearchResult(BaseModel):
    ticker: str
    available: bool
    signal: SignalResponse | None = None


@app.get("/search/{ticker}", response_model=SearchResult)
async def search_ticker(ticker: str):
    """
    Fetch data for any US ticker on demand, compute signal, and return.
    If the ticker isn't in the current dataset, fetch latest bar from Alpaca
    and compute a signal using available indicators.
    """
    ticker = ticker.upper().strip()

    # Already in our dataset — return normally
    if ticker in state.get("tickers", []):
        signal = _compute_signal(ticker)
        return SearchResult(ticker=ticker, available=True, signal=SignalResponse(**signal))

    # Try fetching from Alpaca on demand
    if DATA_SOURCE == "alpaca":
        try:
            from alpaca_data import load_from_alpaca
            import pandas as pd
            from datetime import datetime, timedelta

            end = datetime.now().strftime("%Y-%m-%d")
            start = (datetime.now() - timedelta(days=365)).strftime("%Y-%m-%d")
            new_df = load_from_alpaca([ticker], start=start, end=end)

            if new_df.empty:
                return SearchResult(ticker=ticker, available=False)

            new_df = add_technical_indicators(new_df)
            if new_df.empty:
                return SearchResult(ticker=ticker, available=False)

            # Merge into existing dataset
            combined = pd.concat([state["df"], new_df], ignore_index=True)
            combined = combined.drop_duplicates(subset=["date", "tic"]).sort_values(["date", "tic"])

            new_tickers = sorted(combined["tic"].unique().tolist())
            _, new_obs = _build_env_and_obs(combined, new_tickers)

            state["df"] = combined
            state["tickers"] = new_tickers
            state["obs"] = new_obs

            signal = _compute_signal(ticker)
            return SearchResult(ticker=ticker, available=True, signal=SignalResponse(**signal))

        except Exception as e:
            logger.warning("Search failed for %s: %s", ticker, e)
            return SearchResult(ticker=ticker, available=False)

    # Sample mode — can't fetch arbitrary tickers
    return SearchResult(ticker=ticker, available=False)