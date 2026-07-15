"""
Backtests a trained PPO agent on held-out data and reports the same
risk metrics the Portfolio & Risk dashboard expects: cumulative return,
annualized Sharpe ratio, and max drawdown.

Usage:
    python evaluate.py --source sample
"""

import argparse
import os

import numpy as np
import pandas as pd
import matplotlib.pyplot as plt
from stable_baselines3 import PPO

from config import NASDAQ_TICKERS, TEST_START, TEST_END, MODEL_DIR, RESULTS_DIR
from data_loader import load_data
from indicators import add_technical_indicators
from trading_env import PortfolioTradingEnv


def sharpe_ratio(returns, periods_per_year=252, risk_free=0.0):
    excess = returns - risk_free / periods_per_year
    if excess.std() == 0:
        return 0.0
    return np.sqrt(periods_per_year) * excess.mean() / excess.std()


def max_drawdown(values):
    values = np.asarray(values)
    running_max = np.maximum.accumulate(values)
    drawdowns = (values - running_max) / running_max
    return drawdowns.min()


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--source", default="sample",
                         choices=["sample", "yfinance", "polygon", "csv"])
    parser.add_argument("--csv-path", default="data/sample_ohlcv.csv")
    args = parser.parse_args()

    os.makedirs(RESULTS_DIR, exist_ok=True)

    if args.source == "sample":
        df = pd.read_csv("data/sample_ohlcv.csv", parse_dates=["date"])
        # carve out the last ~20% of dates as the held-out test split
        all_dates = sorted(df["date"].unique())
        split_date = all_dates[int(len(all_dates) * 0.8)]
        df = df[df["date"] >= split_date]
    else:
        df = load_data(NASDAQ_TICKERS, TEST_START, TEST_END,
                        source=args.source, path=args.csv_path)

    df = add_technical_indicators(df)
    tickers = sorted(df["tic"].unique())

    env = PortfolioTradingEnv(df=df, tickers=tickers)
    model_path = os.path.join(MODEL_DIR, "ppo_trading_agent.zip")
    model = PPO.load(model_path)

    obs, _ = env.reset()
    done = False
    while not done:
        action, _ = model.predict(obs, deterministic=True)
        obs, reward, terminated, truncated, info = env.step(action)
        done = terminated or truncated

    values = np.array(env.portfolio_value_history)
    returns = np.diff(values) / values[:-1]

    total_return = values[-1] / values[0] - 1
    sharpe = sharpe_ratio(pd.Series(returns))
    mdd = max_drawdown(values)

    print("\n--- Backtest results ---")
    print(f"Start value:      {values[0]:,.2f}")
    print(f"End value:        {values[-1]:,.2f}")
    print(f"Total return:     {total_return:.2%}")
    print(f"Annualized Sharpe:{sharpe:6.2f}")
    print(f"Max drawdown:     {mdd:.2%}")

    plt.figure(figsize=(10, 5))
    plt.plot(values)
    plt.title("PPO Agent — Portfolio Value (held-out period)")
    plt.xlabel("Trading day")
    plt.ylabel("Portfolio value ($)")
    plt.grid(alpha=0.3)
    out_path = os.path.join(RESULTS_DIR, "equity_curve.png")
    plt.savefig(out_path, dpi=120, bbox_inches="tight")
    print(f"Saved equity curve -> {out_path}")


if __name__ == "__main__":
    main()
