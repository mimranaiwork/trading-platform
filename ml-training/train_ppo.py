"""
Trains a PPO agent on the multi-stock PortfolioTradingEnv.

Usage:
    python train_ppo.py --source sample --timesteps 50000
    python train_ppo.py --source yfinance --timesteps 200000   # needs internet
    python train_ppo.py --source polygon --timesteps 200000    # needs POLYGON_API_KEY
"""

import argparse
import os

import pandas as pd
from stable_baselines3 import PPO
from stable_baselines3.common.vec_env import DummyVecEnv
from stable_baselines3.common.monitor import Monitor

from config import (
    NASDAQ_TICKERS, TRAIN_START, TRAIN_END,
    PPO_PARAMS, MODEL_DIR,
)
from data_loader import load_data
from indicators import add_technical_indicators
from trading_env import PortfolioTradingEnv


def build_env(df, tickers):
    def _make():
        env = PortfolioTradingEnv(df=df, tickers=tickers)
        return Monitor(env)
    return DummyVecEnv([_make])


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--source", default="sample",
                     choices=["sample", "yfinance", "polygon", "alpaca", "csv"])
    parser.add_argument("--csv-path", default="data/sample_ohlcv.csv")
    parser.add_argument("--timesteps", type=int, default=50_000)
    args = parser.parse_args()

    os.makedirs(MODEL_DIR, exist_ok=True)

    print(f"[1/4] Loading data (source={args.source}) ...")
    if args.source == "sample":
        df = pd.read_csv("data/sample_ohlcv.csv", parse_dates=["date"])
    else:
        df = load_data(NASDAQ_TICKERS, TRAIN_START, TRAIN_END,
                        source=args.source, path=args.csv_path)

    print(f"[2/4] Computing indicators ...")
    df = add_technical_indicators(df)

    tickers = sorted(df["tic"].unique())
    print(f"    {len(tickers)} tickers, {df['date'].nunique()} trading days")

    print(f"[3/4] Building environment + PPO agent ...")
    env = build_env(df, tickers)
    model = PPO("MlpPolicy", env, verbose=1, **PPO_PARAMS)

    print(f"[4/4] Training for {args.timesteps:,} timesteps ...")
    model.learn(total_timesteps=args.timesteps)

    model_path = os.path.join(MODEL_DIR, "ppo_trading_agent")
    model.save(model_path)
    print(f"Saved trained model -> {model_path}.zip")


if __name__ == "__main__":
    main()
