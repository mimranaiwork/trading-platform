import { useSelector } from 'react-redux'

const LABEL_COLOR = { BUY: 'text-gain', SELL: 'text-loss', HOLD: 'text-amber' }

export default function SignalPanel({ ticker }) {
  const signal = useSelector((s) => s.signals.byTicker[ticker])

  if (!signal) {
    return (
      <div className="flex h-full flex-col border-l border-hairline p-3">
        <Header />
        <p className="mt-4 text-xs text-mute font-data">Loading signal…</p>
      </div>
    )
  }

  const { compositeScore, label, components } = signal

  return (
    <div className="flex h-full flex-col border-l border-hairline">
      <Header />
      <div className="flex-1 space-y-4 p-3">
        <div className="space-y-2">
          <ComponentBar name="PPO (RL)" value={components.ppo} />
          <ComponentBar name="XGBoost" value={components.xgboost} />
          <ComponentBar name="LSTM" value={components.lstm} />
        </div>

        <div className="border-t border-hairline pt-3">
          <div className="text-xs tracking-wider text-mute uppercase">Composite</div>
          <div className="mt-1 flex items-baseline gap-2">
            <span className={`font-data text-2xl font-semibold ${LABEL_COLOR[label]}`}>{label}</span>
            <span className="font-data text-sm text-mute">{compositeScore.toFixed(3)}</span>
          </div>
        </div>
      </div>
    </div>
  )
}

function Header() {
  return (
    <div className="border-b border-hairline px-3 py-2 text-xs font-semibold tracking-wider text-mute uppercase">
      AI Signal
    </div>
  )
}

function ComponentBar({ name, value }) {
  const pct = Math.min(Math.abs(value) * 100, 100)
  const positive = value >= 0
  return (
    <div>
      <div className="mb-1 flex items-center justify-between text-xs font-data">
        <span className="text-mute">{name}</span>
        <span className={positive ? 'text-gain' : 'text-loss'}>{value.toFixed(3)}</span>
      </div>
      <div className="h-1.5 w-full bg-panel-raised">
        <div
          className={positive ? 'h-full bg-gain' : 'h-full bg-loss'}
          style={{ width: `${pct}%` }}
        />
      </div>
    </div>
  )
}
