"""
Generates a synthetic multi-ticker OHLCV dataset with the same schema as
data_loader.py's real sources. This lets you build, test, and demo the full
training pipeline (indicators -> env -> PPO) without needing live market
data access.

Once you have a real Polygon.io key (or are running this locally with
internet access for yfinance), switch data_loader.load_data(source=...)
and you don't need to touch anything else.

This is NOT real market data -- it's a geometric-Brownian-motion random walk
per ticker, just realistic enough (price level, daily vol) to exercise the
indicator math and the RL environment's reward/action plumbing.
"""

import os
import numpy as np
import pandas as pd

from config import NASDAQ_TICKERS, TRAIN_START, TEST_END, DATA_DIR


def generate_synthetic_ohlcv(tickers, start, end, seed=42) -> pd.DataFrame:
    rng = np.random.default_rng(seed)
    dates = pd.bdate_range(start=start, end=end)  # business days

    frames = []
    for i, tic in enumerate(tickers):
        n = len(dates)
        start_price = rng.uniform(50, 500)
        daily_vol = rng.uniform(0.01, 0.03)
        drift = rng.uniform(-0.0002, 0.0006)

        returns = rng.normal(drift, daily_vol, n)
        close = start_price * np.cumprod(1 + returns)

        high = close * (1 + rng.uniform(0, 0.015, n))
        low = close * (1 - rng.uniform(0, 0.015, n))
        open_ = low + (high - low) * rng.uniform(0, 1, n)
        volume = rng.integers(1_000_000, 20_000_000, n)

        frames.append(pd.DataFrame({
            "date": dates,
            "tic": tic,
            "open": open_,
            "high": high,
            "low": low,
            "close": close,
            "volume": volume,
        }))

    out = pd.concat(frames, ignore_index=True)
    return out.sort_values(["date", "tic"]).reset_index(drop=True)


if __name__ == "__main__":
    os.makedirs(DATA_DIR, exist_ok=True)
    df = generate_synthetic_ohlcv(NASDAQ_TICKERS, TRAIN_START, TEST_END)
    out_path = os.path.join(DATA_DIR, "sample_ohlcv.csv")
    df.to_csv(out_path, index=False)
    print(f"Wrote {len(df):,} rows for {df['tic'].nunique()} tickers -> {out_path}")
    print(df.head())
