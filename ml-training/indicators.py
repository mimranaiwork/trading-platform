"""
Adds technical indicators per-ticker to a long-format OHLCV DataFrame.
These are the same indicators the web dashboard overlays on candlestick
charts (MA / RSI / MACD / Bollinger Bands), so the RL agent is trained on
features consistent with what a trader sees on screen.
"""

import pandas as pd
from ta.trend import SMAIndicator, MACD
from ta.momentum import RSIIndicator
from ta.volatility import BollingerBands

from config import INDICATORS


def add_technical_indicators(df: pd.DataFrame) -> pd.DataFrame:
    """
    df: long format with columns [date, tic, open, high, low, close, volume]
    returns: same df with indicator columns added, NaNs (from indicator
             warm-up windows) dropped.
    """
    out = []
    for tic, g in df.groupby("tic", sort=False):
        g = g.sort_values("date").copy()

        g["sma_10"] = SMAIndicator(close=g["close"], window=10).sma_indicator()
        g["sma_50"] = SMAIndicator(close=g["close"], window=50).sma_indicator()
        g["rsi_14"] = RSIIndicator(close=g["close"], window=14).rsi()

        macd = MACD(close=g["close"])
        g["macd"] = macd.macd()
        g["macd_signal"] = macd.macd_signal()

        bb = BollingerBands(close=g["close"], window=20, window_dev=2)
        g["bb_upper"] = bb.bollinger_hband()
        g["bb_lower"] = bb.bollinger_lband()

        out.append(g)

    result = pd.concat(out, ignore_index=True)
    result = result.dropna(subset=INDICATORS).reset_index(drop=True)
    return result.sort_values(["date", "tic"]).reset_index(drop=True)
