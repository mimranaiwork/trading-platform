import { useSelector } from 'react-redux'
import TickerSearch from './TickerSearch'

export default function Watchlist({ tickers, selected, onSelect, onAdd, onRemove }) {
  const signals = useSelector((s) => s.signals.byTicker)

  return (
    <div className="flex h-full flex-col border-r border-hairline">
      <div className="border-b border-hairline px-3 py-2 text-xs font-semibold tracking-wider text-mute uppercase">
        Watchlist
      </div>

      <TickerSearch onAdd={onAdd} />

      <div className="flex-1 overflow-y-auto">
        {tickers.map((t) => {
          const signal = signals[t]
          const score = signal?.compositeScore ?? signal?.composite_score ?? 0
          const positive = score >= 0
          const isSelected = t === selected
          return (
            <div
              key={t}
              className={`group flex items-center border-b border-hairline transition-colors ${isSelected ? 'bg-panel-raised' : 'hover:bg-panel'
                }`}
              style={isSelected ? { borderLeft: '2px solid #FF9F0A' } : { borderLeft: '2px solid transparent' }}
            >
              <button
                onClick={() => onSelect(t)}
                className="flex flex-1 items-center justify-between px-3 py-2 text-left"
              >
                <span className="font-data text-sm text-ink">{t}</span>
                <span className={`font-data text-xs ${positive ? 'text-gain' : 'text-loss'}`}>
                  {positive ? '▲' : '▼'} {Math.abs(score * 100).toFixed(1)}
                </span>
              </button>
              {/* Remove button — only show on hover, never for the last ticker */}
              {tickers.length > 1 && (
                <button
                  onClick={() => onRemove(t)}
                  className="hidden px-2 py-2 font-data text-xs text-mute hover:text-loss group-hover:block"
                  title={`Remove ${t}`}
                >
                  ✕
                </button>
              )}
            </div>
          )
        })}
      </div>

      <div className="border-t border-hairline px-3 py-1.5 font-data text-xs text-mute">
        {tickers.length} ticker{tickers.length !== 1 ? 's' : ''}
      </div>
    </div>
  )
}