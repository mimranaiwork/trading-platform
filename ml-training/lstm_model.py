"""
LSTM leg of the ML ensemble.

A small PyTorch LSTM that takes the last LOOKBACK days of (close, volume,
indicators) per ticker and predicts the next-day return. This is the
sequence-modeling complement to XGBoost's tabular/snapshot approach.
"""

import os
import numpy as np
import pandas as pd
import torch
import torch.nn as nn
from torch.utils.data import Dataset, DataLoader

from config import INDICATORS, MODEL_DIR

FEATURE_COLS = ["close", "volume"] + INDICATORS
LOOKBACK = 20  # trading days of history fed to the LSTM per prediction


class SequenceDataset(Dataset):
    def __init__(self, df: pd.DataFrame, lookback=LOOKBACK):
        self.X, self.y, self.scalers = [], [], {}
        for tic, g in df.groupby("tic", sort=False):
            g = g.sort_values("date").reset_index(drop=True)
            feats = g[FEATURE_COLS].values.astype(np.float32)

            mean, std = feats.mean(axis=0), feats.std(axis=0) + 1e-8
            feats_norm = (feats - mean) / std
            self.scalers[tic] = (mean, std)

            close = g["close"].values.astype(np.float32)
            returns = np.zeros_like(close)
            returns[:-1] = (close[1:] - close[:-1]) / close[:-1]

            for t in range(lookback, len(g) - 1):
                self.X.append(feats_norm[t - lookback:t])
                self.y.append(returns[t])

        self.X = torch.tensor(np.array(self.X), dtype=torch.float32)
        self.y = torch.tensor(np.array(self.y), dtype=torch.float32).unsqueeze(-1)

    def __len__(self):
        return len(self.X)

    def __getitem__(self, idx):
        return self.X[idx], self.y[idx]


class LSTMForecaster(nn.Module):
    def __init__(self, n_features, hidden_size=64, num_layers=2):
        super().__init__()
        self.lstm = nn.LSTM(n_features, hidden_size, num_layers,
                             batch_first=True, dropout=0.2)
        self.head = nn.Sequential(
            nn.Linear(hidden_size, 32), nn.ReLU(), nn.Linear(32, 1)
        )

    def forward(self, x):
        out, _ = self.lstm(x)
        last_step = out[:, -1, :]
        return self.head(last_step)


def train_lstm(df: pd.DataFrame, epochs=10, batch_size=64, save=True):
    dataset = SequenceDataset(df)
    n_val = max(1, int(len(dataset) * 0.2))
    train_set, val_set = torch.utils.data.random_split(
        dataset, [len(dataset) - n_val, n_val],
        generator=torch.Generator().manual_seed(42),
    )
    train_loader = DataLoader(train_set, batch_size=batch_size, shuffle=True)
    val_loader = DataLoader(val_set, batch_size=batch_size, shuffle=False)

    model = LSTMForecaster(n_features=len(FEATURE_COLS))
    optimizer = torch.optim.Adam(model.parameters(), lr=1e-3)
    loss_fn = nn.MSELoss()

    for epoch in range(epochs):
        model.train()
        train_loss = 0.0
        for xb, yb in train_loader:
            optimizer.zero_grad()
            pred = model(xb)
            loss = loss_fn(pred, yb)
            loss.backward()
            optimizer.step()
            train_loss += loss.item() * len(xb)
        train_loss /= len(train_set)

        model.eval()
        val_loss = 0.0
        with torch.no_grad():
            for xb, yb in val_loader:
                pred = model(xb)
                val_loss += loss_fn(pred, yb).item() * len(xb)
        val_loss /= len(val_set)

        print(f"epoch {epoch+1}/{epochs}  train_mse={train_loss:.6f}  val_mse={val_loss:.6f}")

    if save:
        os.makedirs(MODEL_DIR, exist_ok=True)
        path = os.path.join(MODEL_DIR, "lstm_forecaster.pt")
        torch.save({
            "state_dict": model.state_dict(),
            "feature_cols": FEATURE_COLS,
            "lookback": LOOKBACK,
            "scalers": dataset.scalers,
        }, path)
        print(f"Saved -> {path}")

    return model, dataset.scalers


def load_lstm(path=None):
    path = path or os.path.join(MODEL_DIR, "lstm_forecaster.pt")
    checkpoint = torch.load(path, weights_only=False)
    model = LSTMForecaster(n_features=len(checkpoint["feature_cols"]))
    model.load_state_dict(checkpoint["state_dict"])
    model.eval()
    return model, checkpoint


def predict_next_return(model, checkpoint, tic_df: pd.DataFrame, tic: str) -> float:
    """tic_df: last `lookback` rows (sorted by date) for one ticker, with FEATURE_COLS."""
    mean, std = checkpoint["scalers"][tic]
    feats = tic_df[checkpoint["feature_cols"]].values.astype(np.float32)
    feats_norm = (feats - mean) / std
    x = torch.tensor(feats_norm[-checkpoint["lookback"]:]).unsqueeze(0)
    with torch.no_grad():
        pred = model(x)
    return float(pred.item())


if __name__ == "__main__":
    from indicators import add_technical_indicators

    from data_loader import load_data
    from config import NASDAQ_TICKERS, TRAIN_START, TRAIN_END
    df = load_data(NASDAQ_TICKERS, TRAIN_START, TRAIN_END, source="alpaca")
    df = add_technical_indicators(df)
    train_lstm(df, epochs=5)
