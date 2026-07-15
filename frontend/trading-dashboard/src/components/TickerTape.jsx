import { useSelector } from 'react-redux'

export default function TickerTape({ tickers }) {
  const signals = useSelector((s) => s.signals.byTicker)

  const items = tickers.map((t) => {
    const signal = signals[t]
    const score = signal?.compositeScore ?? 0
    const positive = score >= 0
    return (
      <span key={t} className="flex items-center gap-2 px-4 font-data text-sm whitespace-nowrap">
        <span className="text-ink">{t}</span>
        <span className={positive ? 'text-gain' : 'text-loss'}>
          {positive ? '▲' : '▼'} {Math.abs(score * 100).toFixed(2)}
        </span>
        <span className="text-mute">▌</span>
      </span>
    )
  })

  return (
    <div className="overflow-hidden border-b border-amber/30 bg-void py-1.5">
      <div className="ticker-track">
        {items}
        {items}
      </div>
    </div>
  )
}
