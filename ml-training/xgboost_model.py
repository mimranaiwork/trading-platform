"""
XGBoost leg of the ML ensemble.

Predicts the probability that each ticker's close price will be higher
N days from now, using the same technical indicators the dashboard charts
show (SMA/RSI/MACD/BB) plus simple price-action features.

This is a classification model (direction), complementary to the LSTM
(price-sequence regression) and PPO (portfolio-allocation policy) legs.
"""

import os
import joblib
import numpy as np
import pandas as pd
from xgboost import XGBClassifier
from sklearn.model_selection import train_test_split
from sklearn.metrics import accuracy_score, roc_auc_score

from config import INDICATORS, MODEL_DIR

FEATURE_COLS = INDICATORS + ["open", "high", "low", "close", "volume"]
LOOKAHEAD_DAYS = 5  # predict direction 5 trading days ahead


def build_features_and_labels(df: pd.DataFrame, lookahead=LOOKAHEAD_DAYS):
    """
    df must already have technical indicators added (see indicators.py).
    Returns X (features), y (1 if close[t+lookahead] > close[t], else 0),
    grouped per ticker so labels never leak across ticker boundaries.
    """
    rows = []
    for tic, g in df.groupby("tic", sort=False):
        g = g.sort_values("date").reset_index(drop=True)
        future_close = g["close"].shift(-lookahead)
        label = (future_close > g["close"]).astype(int)
        feats = g[FEATURE_COLS].copy()
        feats["label"] = label
        feats["tic"] = tic
        feats["date"] = g["date"]
        rows.append(feats)

    full = pd.concat(rows, ignore_index=True)
    full = full.dropna(subset=["label"])  # drop rows where future window runs off the end
    X = full[FEATURE_COLS]
    y = full["label"]
    return X, y, full[["date", "tic"]]


def train_xgboost(df: pd.DataFrame, save=True):
    X, y, meta = build_features_and_labels(df)
    X_train, X_test, y_train, y_test = train_test_split(
        X, y, test_size=0.2, shuffle=False  # time-ordered split, no shuffling
    )

    model = XGBClassifier(
        n_estimators=200,
        max_depth=4,
        learning_rate=0.05,
        subsample=0.8,
        colsample_bytree=0.8,
        eval_metric="logloss",
    )
    model.fit(X_train, y_train)

    preds = model.predict(X_test)
    probs = model.predict_proba(X_test)[:, 1]
    acc = accuracy_score(y_test, preds)
    try:
        auc = roc_auc_score(y_test, probs)
    except ValueError:
        auc = float("nan")

    print(f"XGBoost — test accuracy: {acc:.3f}, AUC: {auc:.3f}")

    if save:
        os.makedirs(MODEL_DIR, exist_ok=True)
        path = os.path.join(MODEL_DIR, "xgboost_direction.joblib")
        joblib.dump(model, path)
        print(f"Saved -> {path}")

    return model, {"accuracy": acc, "auc": auc}


def load_xgboost(path=None):
    path = path or os.path.join(MODEL_DIR, "xgboost_direction.joblib")
    return joblib.load(path)


def predict_proba_up(model, latest_row: pd.Series) -> float:
    """latest_row must contain FEATURE_COLS. Returns P(price up in LOOKAHEAD_DAYS)."""
    # latest_row is a mixed-dtype Series (it also carries 'date'/'tic'), so a
    # naive .to_frame().T keeps everything as dtype=object. Build a clean
    # float64 single-row frame instead.
    X = pd.DataFrame([latest_row[FEATURE_COLS].astype(float)], columns=FEATURE_COLS)
    return float(model.predict_proba(X)[0, 1])


if __name__ == "__main__":
    from indicators import add_technical_indicators

    from data_loader import load_data
    from config import NASDAQ_TICKERS, TRAIN_START, TRAIN_END
    df = load_data(NASDAQ_TICKERS, TRAIN_START, TRAIN_END, source="alpaca")
    df = add_technical_indicators(df)
    train_xgboost(df)
