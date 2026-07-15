"""
Combines the three model legs into a single per-ticker signal:

  - PPO:      portfolio-level action weight for the ticker (continuous, [-1,1])
  - XGBoost:  P(price up in N days) (probability, [0,1] -> rescaled to [-1,1])
  - LSTM:     predicted next-day return (continuous, rescaled via tanh)

Ensemble score = weighted average of the three, each first normalized to
the same [-1, 1] "bearish to bullish" scale. This is intentionally simple
(a weighted vote) so it's easy to reason about and tune; swap in something
fancier (stacked meta-model, confidence-weighted voting, etc.) once you
have real performance data to optimize against.
"""

import numpy as np
import pandas as pd
from stable_baselines3 import PPO

from config import MODEL_DIR, INDICATORS
from xgboost_model import load_xgboost, predict_proba_up, FEATURE_COLS as XGB_FEATURES
from lstm_model import load_lstm, predict_next_return, LOOKBACK

ENSEMBLE_WEIGHTS = {"ppo": 0.4, "xgboost": 0.3, "lstm": 0.3}


class EnsembleSignalEngine:
    """Loads all three trained models once; call get_signal() per request."""

    def __init__(self, model_dir=MODEL_DIR):
        self.ppo_model = PPO.load(f"{model_dir}/ppo_trading_agent.zip")
        self.xgb_model = load_xgboost(f"{model_dir}/xgboost_direction.joblib")
        self.lstm_model, self.lstm_checkpoint = load_lstm(f"{model_dir}/lstm_forecaster.pt")

    def _ppo_weights(self, obs: np.ndarray) -> np.ndarray:
        """obs must match PortfolioTradingEnv's observation layout."""
        action, _ = self.ppo_model.predict(obs, deterministic=True)
        return np.clip(action, -1, 1)

    def _xgb_score(self, latest_row: pd.Series) -> float:
        p_up = predict_proba_up(self.xgb_model, latest_row)
        return float(2 * p_up - 1)  # rescale [0,1] -> [-1,1]

    def _lstm_score(self, tic_history: pd.DataFrame, tic: str) -> float:
        pred_return = predict_next_return(self.lstm_model, self.lstm_checkpoint, tic_history, tic)
        return float(np.tanh(pred_return * 50))  # squash small returns into [-1,1]

    def get_signal(self, tic: str, latest_row: pd.Series,
                    tic_history: pd.DataFrame, ppo_action_for_tic: float) -> dict:
        """
        tic:                 ticker symbol
        latest_row:          most recent row (with indicators) for this ticker
        tic_history:         last LOOKBACK rows (with indicators) for this ticker, sorted by date
        ppo_action_for_tic:  this ticker's component of the PPO action vector
                              (computed once per portfolio call, not per-ticker --
                              see ai-engine/main.py for how the full observation is built)
        """
        xgb_score = self._xgb_score(latest_row)
        lstm_score = self._lstm_score(tic_history, tic)
        ppo_score = float(np.clip(ppo_action_for_tic, -1, 1))

        composite = (
            ENSEMBLE_WEIGHTS["ppo"] * ppo_score
            + ENSEMBLE_WEIGHTS["xgboost"] * xgb_score
            + ENSEMBLE_WEIGHTS["lstm"] * lstm_score
        )

        if composite > 0.15:
            label = "BUY"
        elif composite < -0.15:
            label = "SELL"
        else:
            label = "HOLD"

        return {
            "ticker": tic,
            "composite_score": round(composite, 4),
            "label": label,
            "components": {
                "ppo": round(ppo_score, 4),
                "xgboost": round(xgb_score, 4),
                "lstm": round(lstm_score, 4),
            },
        }
