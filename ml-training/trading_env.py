"""
PortfolioTradingEnv
--------------------
A multi-stock, continuous-action portfolio trading environment, designed in
the same spirit as FinRL-Meta's StockTradingEnv but kept dependency-light
and gymnasium-native so it plugs straight into stable-baselines3.

State (per step):
    [ cash_pct, holdings_pct_per_ticker..., close_price_per_ticker...,
      indicators_per_ticker... ]
  All monetary quantities are normalized so the agent generalizes across
  price scales and portfolio sizes.

Action (per step):
    One value in [-1, 1] per ticker.
    -1  -> sell up to HMAX shares of that ticker
     0  -> hold
    +1  -> buy up to HMAX shares of that ticker
  Actions are executed sequentially: sells first (raise cash), then buys
  (so the agent can't "overdraw" cash within a single step).

Reward:
    Change in total portfolio value (cash + holdings * price) between
    steps, scaled by REWARD_SCALING. This is the standard FinRL reward
    formulation for portfolio-management tasks.
"""

import numpy as np
import gymnasium as gym
from gymnasium import spaces

from config import INDICATORS, INITIAL_AMOUNT, HMAX, TRANSACTION_COST_PCT, REWARD_SCALING


class PortfolioTradingEnv(gym.Env):
    metadata = {"render_modes": ["human"]}

    def __init__(self, df, tickers, initial_amount=INITIAL_AMOUNT, hmax=HMAX,
                 transaction_cost_pct=TRANSACTION_COST_PCT,
                 reward_scaling=REWARD_SCALING, indicators=INDICATORS):
        super().__init__()
        self.tickers = list(tickers)
        self.n = len(self.tickers)
        self.indicators = indicators
        self.initial_amount = initial_amount
        self.hmax = hmax
        self.transaction_cost_pct = transaction_cost_pct
        self.reward_scaling = reward_scaling

        # Pivot into per-day matrices, keeping only dates common to ALL tickers
        self.dates = sorted(set(df["date"]))
        pivot_close = df.pivot(index="date", columns="tic", values="close")[self.tickers]
        pivot_close = pivot_close.dropna()
        self.dates = list(pivot_close.index)
        self.price_matrix = pivot_close.values  # (T, n)

        ind_mats = []
        for col in self.indicators:
            piv = df.pivot(index="date", columns="tic", values=col)[self.tickers]
            piv = piv.loc[self.dates]
            ind_mats.append(piv.values)
        # (T, n_indicators, n) -> transpose to (T, n, n_indicators)
        self.indicator_matrix = np.stack(ind_mats, axis=1).transpose(0, 2, 1)

        self.T = len(self.dates)
        self.day = 0

        obs_dim = 1 + self.n + self.n + self.n * len(self.indicators)
        self.observation_space = spaces.Box(low=-np.inf, high=np.inf, shape=(obs_dim,), dtype=np.float32)
        self.action_space = spaces.Box(low=-1, high=1, shape=(self.n,), dtype=np.float32)

        self.cash = None
        self.holdings = None
        self.portfolio_value_history = []

    # ------------------------------------------------------------------ #
    def _get_obs(self):
        prices = self.price_matrix[self.day]
        portfolio_value = self.cash + np.sum(self.holdings * prices)
        cash_pct = self.cash / portfolio_value
        holdings_pct = (self.holdings * prices) / portfolio_value
        norm_prices = prices / self.price_matrix[0]          # relative to day-0 price
        ind = self.indicator_matrix[self.day].flatten()
        ind_norm = np.tanh(ind / 100.0)                       # keep indicator scale bounded

        obs = np.concatenate([[cash_pct], holdings_pct, norm_prices, ind_norm]).astype(np.float32)
        return obs

    def _portfolio_value(self, day=None):
        day = self.day if day is None else day
        return self.cash + np.sum(self.holdings * self.price_matrix[day])

    # ------------------------------------------------------------------ #
    def reset(self, *, seed=None, options=None):
        super().reset(seed=seed)
        self.day = 0
        self.cash = float(self.initial_amount)
        self.holdings = np.zeros(self.n, dtype=np.float64)
        self.portfolio_value_history = [self._portfolio_value()]
        return self._get_obs(), {}

    def step(self, action):
        action = np.clip(action, -1, 1)
        prices = self.price_matrix[self.day]
        prev_value = self._portfolio_value()

        # 1) Sells first (free up cash)
        for i in np.argsort(action):  # sells (negative) processed first naturally
            if action[i] < 0:
                shares_to_sell = min(self.holdings[i], -action[i] * self.hmax)
                proceeds = shares_to_sell * prices[i] * (1 - self.transaction_cost_pct)
                self.cash += proceeds
                self.holdings[i] -= shares_to_sell

        # 2) Buys
        for i in range(self.n):
            if action[i] > 0:
                max_affordable = self.cash / (prices[i] * (1 + self.transaction_cost_pct) + 1e-8)
                shares_to_buy = min(action[i] * self.hmax, max_affordable)
                shares_to_buy = max(shares_to_buy, 0)
                cost = shares_to_buy * prices[i] * (1 + self.transaction_cost_pct)
                self.cash -= cost
                self.holdings[i] += shares_to_buy

        # Advance time
        terminated = self.day >= self.T - 2
        if not terminated:
            self.day += 1

        new_value = self._portfolio_value()
        reward = (new_value - prev_value) * self.reward_scaling
        self.portfolio_value_history.append(new_value)

        truncated = False
        info = {"portfolio_value": new_value, "cash": self.cash}
        return self._get_obs(), reward, terminated, truncated, info

    def render(self):
        print(f"Day {self.day}/{self.T}  Portfolio value: {self._portfolio_value():,.2f}")
