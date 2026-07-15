import { useState, useRef, useEffect } from 'react'
import client from '../api/client'

// Common US tickers for quick suggestions
const SUGGESTIONS = [
  'AAPL', 'MSFT', 'AMZN', 'GOOGL', 'META', 'NVDA', 'TSLA', 'AVGO', 'COST', 'NFLX',
  'AMD', 'INTC', 'QCOM', 'ADBE', 'ORCL', 'CRM', 'SHOP', 'UBER', 'LYFT', 'SNAP',
  'COIN', 'HOOD', 'PLTR', 'SOFI', 'RBLX', 'SPOT', 'DKNG', 'ABNB', 'DASH', 'NKLA',
  'JPM', 'BAC', 'GS', 'MS', 'WFC', 'V', 'MA', 'PYPL', 'SQ', 'AFRM',
  'SPY', 'QQQ', 'DIA', 'IWM', 'VTI', 'ARKK', 'GLD', 'SLV', 'USO', 'TLT',
]

export default function TickerSearch({ onAdd }) {
  const [query, setQuery] = useState('')
  const [status, setStatus] = useState('idle') // idle | loading | found | notfound | error
  const [result, setResult] = useState(null)
  const [showSuggestions, setShowSuggestions] = useState(false)
  const inputRef = useRef(null)

  const filtered = query.length >= 1
    ? SUGGESTIONS.filter(t => t.startsWith(query.toUpperCase())).slice(0, 6)
    : []

  async function search(ticker) {
    const t = ticker.toUpperCase().trim()
    if (!t) return
    setQuery(t)
    setShowSuggestions(false)
    setStatus('loading')
    setResult(null)

    try {
      const { data } = await client.get(`/signals/search/${t}`)
      if (data.available) {
        setStatus('found')
        setResult(data)
      } else {
        setStatus('notfound')
      }
    } catch {
      setStatus('error')
    }
  }

  function handleAdd() {
    if (result?.ticker) {
      onAdd(result.ticker)
      setQuery('')
      setStatus('idle')
      setResult(null)
    }
  }

  function handleKey(e) {
    if (e.key === 'Enter') search(query)
    if (e.key === 'Escape') {
      setShowSuggestions(false)
      setQuery('')
      setStatus('idle')
    }
  }

  // Close suggestions on outside click
  useEffect(() => {
    const handler = (e) => {
      if (!inputRef.current?.contains(e.target)) setShowSuggestions(false)
    }
    document.addEventListener('mousedown', handler)
    return () => document.removeEventListener('mousedown', handler)
  }, [])

  return (
    <div className="border-b border-hairline p-2">
      <div className="relative" ref={inputRef}>
        <div className="flex gap-1">
          <input
            type="text"
            value={query}
            onChange={e => { setQuery(e.target.value.toUpperCase()); setShowSuggestions(true); setStatus('idle') }}
            onKeyDown={handleKey}
            onFocus={() => setShowSuggestions(true)}
            placeholder="Search ticker…"
            maxLength={6}
            className="w-full border border-hairline bg-void px-2 py-1 font-data text-xs text-ink placeholder-mute outline-none focus:border-amber"
          />
          <button
            onClick={() => search(query)}
            disabled={!query || status === 'loading'}
            className="border border-hairline px-2 py-1 font-data text-xs text-mute transition-colors hover:border-amber hover:text-amber disabled:opacity-40"
          >
            {status === 'loading' ? '…' : '↵'}
          </button>
        </div>

        {/* Autocomplete suggestions */}
        {showSuggestions && filtered.length > 0 && (
          <div className="absolute left-0 right-0 top-full z-50 border border-hairline bg-panel shadow-lg">
            {filtered.map(t => (
              <button
                key={t}
                onMouseDown={() => search(t)}
                className="flex w-full items-center px-2 py-1 font-data text-xs text-ink hover:bg-panel-raised"
              >
                {t}
              </button>
            ))}
          </div>
        )}
      </div>

      {/* Result feedback */}
      {status === 'found' && result && (
        <div className="mt-1 flex items-center justify-between">
          <div className="font-data text-xs">
            <span className="text-ink">{result.ticker}</span>
            {result.signal && (
              <span className={`ml-2 ${result.signal.label === 'BUY' ? 'text-gain' :
                result.signal.label === 'SELL' ? 'text-loss' : 'text-amber'
                }`}>
                {result.signal.label} {result.signal.composite_score.toFixed(3)}
              </span>
            )}
          </div>
          <button
            onClick={handleAdd}
            className="border border-gain px-2 py-0.5 font-data text-xs text-gain hover:bg-gain/10"
          >
            + Add
          </button>
        </div>
      )}

      {status === 'notfound' && (
        <p className="mt-1 font-data text-xs text-loss">
          {query} not found or no data available
        </p>
      )}

      {status === 'error' && (
        <p className="mt-1 font-data text-xs text-mute">
          Search unavailable — check AI engine
        </p>
      )}
    </div>
  )
}