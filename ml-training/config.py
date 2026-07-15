"""
Configuration for the PPO trading-agent training pipeline.
Mirrors the data/feature choices in the trading platform spec:
MA / RSI / MACD / Bollinger Bands overlays, NASDAQ universe.
"""

# --- Universe -----------------------------------------------------------
# Demo subset of liquid NASDAQ names. Swap in your full watchlist later.
NASDAQ_TICKERS = [
    "AAPL", "MSFT", "AMZN", "GOOGL", "META",
    "NVDA", "TSLA", "AVGO", "COST", "NFLX","SPUS",
]

# --- Date ranges ----------------------------------------------------------
TRAIN_START = "2022-01-01"
TRAIN_END = "2023-12-31"
TEST_START = "2024-01-01"
TEST_END = "2024-12-31"

# --- Technical indicators (must match the chart overlays in the spec) -----
INDICATORS = [
    "sma_10",
    "sma_50",
    "rsi_14",
    "macd",
    "macd_signal",
    "bb_upper",
    "bb_lower",
]

# --- Portfolio / environment settings -------------------------------------
INITIAL_AMOUNT = 1_000_000        # starting capital (institutional scale)
HMAX = 100                        # max shares tradable per ticker per step
TRANSACTION_COST_PCT = 0.001      # 10 bps per trade, each side
REWARD_SCALING = 1e-4             # keeps PPO advantage magnitudes sane

# --- PPO hyperparameters ---------------------------------------------------
PPO_PARAMS = {
    "n_steps": 2048,
    "ent_coef": 0.01,
    "learning_rate": 2.5e-4,
    "batch_size": 128,
    "gamma": 0.99,
}

# --- Paths ------------------------------------------------------------------
DATA_DIR = "data"
MODEL_DIR = "models"
RESULTS_DIR = "results"
