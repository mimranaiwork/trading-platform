"""
Data loader for the trading environment.

Two sources are supported:
  - "yfinance"  -> free, good for local development/training (requires internet)
  - "polygon"   -> production adapter stub; fill in your Polygon.io API key
                   when you move off the free tier. Same output schema, so
                   nothing downstream (indicators, env, training) needs to change.

If neither is reachable (e.g. sandboxed/offline environment), use
generate_sample_data.py to create a synthetic dataset with the same schema
so the rest of the pipeline can be built and tested end-to-end.
"""

import os
import pandas as pd


REQUIRED_COLUMNS = ["date", "tic", "open", "high", "low", "close", "volume"]


def load_from_yfinance(tickers, start, end) -> pd.DataFrame:
    """Fetch daily OHLCV data for a list of tickers via yfinance."""
    import yfinance as yf

    frames = []
    for tic in tickers:
        df = yf.download(tic, start=start, end=end, progress=False, auto_adjust=True)
        if df.empty:
            print(f"[warn] no data returned for {tic}")
            continue
        df = df.reset_index()
        df.columns = [c.lower() if isinstance(c, str) else c[0].lower() for c in df.columns]
        df["tic"] = tic
        df = df.rename(columns={"date": "date"})
        frames.append(df[REQUIRED_COLUMNS])

    if not frames:
        raise RuntimeError("No data fetched for any ticker.")

    out = pd.concat(frames, ignore_index=True)
    out["date"] = pd.to_datetime(out["date"])
    return out.sort_values(["date", "tic"]).reset_index(drop=True)


def load_from_polygon(tickers, start, end, api_key=None) -> pd.DataFrame:
    """
    Production data adapter for Polygon.io.

    Fill this in once you have an API key:
      GET https://api.polygon.io/v2/aggs/ticker/{ticker}/range/1/day/{start}/{end}
          ?adjusted=true&sort=asc&apiKey={api_key}

    Must return a DataFrame with REQUIRED_COLUMNS so it's a drop-in
    replacement for load_from_yfinance() everywhere else in the pipeline.
    """
    api_key = api_key or os.environ.get("POLYGON_API_KEY")
    if not api_key:
        raise RuntimeError(
            "Set POLYGON_API_KEY env var or pass api_key= to use the Polygon adapter."
        )

    import requests

    frames = []
    for tic in tickers:
        url = (
            f"https://api.polygon.io/v2/aggs/ticker/{tic}/range/1/day/"
            f"{start}/{end}?adjusted=true&sort=asc&limit=50000&apiKey={api_key}"
        )
        resp = requests.get(url, timeout=30)
        resp.raise_for_status()
        results = resp.json().get("results", [])
        if not results:
            print(f"[warn] no Polygon data returned for {tic}")
            continue
        df = pd.DataFrame(results)
        df["date"] = pd.to_datetime(df["t"], unit="ms")
        df = df.rename(columns={"o": "open", "h": "high", "l": "low", "c": "close", "v": "volume"})
        df["tic"] = tic
        frames.append(df[REQUIRED_COLUMNS])

    if not frames:
        raise RuntimeError("No data fetched for any ticker from Polygon.")

    out = pd.concat(frames, ignore_index=True)
    return out.sort_values(["date", "tic"]).reset_index(drop=True)


def load_data(tickers, start, end, source="yfinance", **kwargs) -> pd.DataFrame:
    if source == "yfinance":
        return load_from_yfinance(tickers, start, end)
    elif source == "polygon":
        return load_from_polygon(tickers, start, end, **kwargs)
    elif source == "alpaca":
        from alpaca_data import load_from_alpaca
        return load_from_alpaca(tickers, start, end)
    elif source == "csv":
        path = kwargs["path"]
        df = pd.read_csv(path, parse_dates=["date"])
        return df[REQUIRED_COLUMNS].sort_values(["date", "tic"]).reset_index(drop=True)
    else:
        raise ValueError(f"Unknown source: {source}")
