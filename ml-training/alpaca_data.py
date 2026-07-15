from dotenv import load_dotenv
load_dotenv()
"""
Alpaca Markets data adapter.

Covers two use cases:
  1. Historical OHLCV bars  -> training XGBoost / LSTM
  2. Live bar streaming     -> tick-driven SignalR pushes via ai-engine

Requires environment variables:
  ALPACA_API_KEY    - your Alpaca Key ID
  ALPACA_SECRET_KEY - your Alpaca Secret Key

Free paper-trading account gives you real-time IEX data, enough for
development and paper execution. Upgrade to a live account for full
consolidated tape.

Install: pip install alpaca-py
"""
from dotenv import load_dotenv
load_dotenv()
import os
import asyncio
import logging
from datetime import datetime, timezone

import pandas as pd
from alpaca.data.historical import StockHistoricalDataClient
from alpaca.data.live import StockDataStream
from alpaca.data.requests import StockBarsRequest, StockLatestBarRequest
from alpaca.data.timeframe import TimeFrame, TimeFrameUnit

logger = logging.getLogger(__name__)


def _get_credentials():
    key = os.environ.get("ALPACA_API_KEY")
    secret = os.environ.get("ALPACA_SECRET_KEY")
    if not key or not secret:
        raise RuntimeError(
            "Set ALPACA_API_KEY and ALPACA_SECRET_KEY environment variables "
            "to use the Alpaca data adapter. Free account at app.alpaca.markets."
        )
    return key, secret


# ── 1. Historical bars ───────────────────────────────────────────────────────

def load_from_alpaca(tickers: list[str], start: str, end: str) -> pd.DataFrame:
    """
    Fetch daily OHLCV bars from Alpaca for the given date range.
    Returns a long-format DataFrame with the same schema as data_loader.py's
    other sources, so the indicators / training pipeline doesn't need changes.

      columns: date, tic, open, high, low, close, volume
    """
    key, secret = _get_credentials()
    client = StockHistoricalDataClient(api_key=key, secret_key=secret)

    req = StockBarsRequest(
        symbol_or_symbols=tickers,
        timeframe=TimeFrame(1, TimeFrameUnit.Day),
        start=datetime.fromisoformat(start).replace(tzinfo=timezone.utc),
        end=datetime.fromisoformat(end).replace(tzinfo=timezone.utc),
        adjustment="all",          # corporate-action adjusted prices
        
    )

    bars = client.get_stock_bars(req)
    df = bars.df.reset_index()    # MultiIndex (symbol, timestamp) -> flat

    # Normalise column names to match our pipeline schema
    df = df.rename(columns={
        "symbol": "tic",
        "timestamp": "date",
    })
    df["date"] = pd.to_datetime(df["date"]).dt.normalize()  # keep date only
    df = df[["date", "tic", "open", "high", "low", "close", "volume"]]
    df = df.sort_values(["date", "tic"]).reset_index(drop=True)
    logger.info("Alpaca: fetched %d rows for %d tickers", len(df), df["tic"].nunique())
    return df


def get_latest_bars(tickers: list[str]) -> dict[str, dict]:
    """
    Fetch the most recent completed bar for each ticker.
    Returns {ticker: {open, high, low, close, volume, timestamp}}.
    Used by the AI engine to refresh its feature set on demand.
    """
    key, secret = _get_credentials()
    client = StockHistoricalDataClient(api_key=key, secret_key=secret)

    bars = client.get_stock_latest_bar(req)
    return {
        tic: {
            "open": bar.open, "high": bar.high,
            "low": bar.low, "close": bar.close,
            "volume": bar.volume,
            "timestamp": bar.timestamp.isoformat(),
        }
        for tic, bar in bars.items()
    }


# ── 2. Live streaming ─────────────────────────────────────────────────────────

class AlpacaTickStreamer:
    """
    Opens a WebSocket to Alpaca's real-time feed and fires a callback
    whenever a new 1-minute bar arrives for any subscribed ticker.

    Usage:
        streamer = AlpacaTickStreamer(tickers, on_bar=my_async_callback)
        await streamer.start()   # runs until cancelled

    The callback receives (ticker: str, bar: dict) where bar keys match
    the schema of get_latest_bars().
    """

    def __init__(self, tickers: list[str], on_bar):
        self.tickers = tickers
        self._on_bar = on_bar
        key, secret = _get_credentials()


    async def _handle_bar(self, bar):
        payload = {
            "open":    bar.open,
            "high":    bar.high,
            "low":     bar.low,
            "close":   bar.close,
            "volume":  bar.volume,
            "timestamp": bar.timestamp.isoformat(),
        }
        try:
            await self._on_bar(bar.symbol, payload)
        except Exception as exc:
            logger.warning("on_bar callback error: %s", exc)

    async def start(self):
        """Subscribe and block until cancelled."""
        self._stream.subscribe_bars(self._handle_bar, *self.tickers)
        logger.info("Alpaca stream: subscribing to %s", self.tickers)
        await self._stream._run_forever()

    def stop(self):
        self._stream.stop()


# ── Quick smoke-test ─────────────────────────────────────────────────────────
if __name__ == "__main__":
    import sys
    logging.basicConfig(level=logging.INFO)
    tickers = (sys.argv[1:] or ["AAPL", "MSFT", "NVDA"])

    print("Testing historical bars (last 5 trading days)…")
    df = load_from_alpaca(tickers, start="2024-12-01", end="2024-12-31")
    print(df.tail())

    print("\nTesting latest bars…")
    latest = get_latest_bars(tickers)
    for tic, bar in latest.items():
        print(f"  {tic}: close={bar['close']}  @{bar['timestamp']}")
