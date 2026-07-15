import { useEffect, useState, useCallback } from 'react'
import { useDispatch, useSelector } from 'react-redux'
import { useNavigate } from 'react-router-dom'
import { fetchSignals, signalReceived } from '../store/signalsSlice'
import { logout } from '../store/authSlice'
import { useSignalR } from '../hooks/useSignalR'
import TickerTape from '../components/TickerTape'
import Watchlist from '../components/Watchlist'
import CandlestickChart from '../components/CandlestickChart'
import SignalPanel from '../components/SignalPanel'
import PortfolioBar from '../components/PortfolioBar'
import client from '../api/client'

const DEFAULT_TICKERS = ['AAPL', 'AMZN', 'AVGO', 'COST', 'GOOGL', 'META', 'MSFT', 'NFLX', 'NVDA', 'TSLA', 'SPUS']
const STORAGE_KEY = 'watchlist_tickers'

function loadSavedTickers() {
  try {
    const saved = localStorage.getItem(STORAGE_KEY)
    if (saved) {
      const parsed = JSON.parse(saved)
      if (Array.isArray(parsed) && parsed.length > 0) return parsed
    }
  } catch { }
  return DEFAULT_TICKERS
}

export default function Dashboard() {
  const [tickers, setTickers] = useState(loadSavedTickers)
  const [selected, setSelected] = useState(tickers[0])
  const dispatch = useDispatch()
  const navigate = useNavigate()
  const username = useSelector((s) => s.auth.username)

  // Persist watchlist to localStorage
  useEffect(() => {
    localStorage.setItem(STORAGE_KEY, JSON.stringify(tickers))
  }, [tickers])

  useEffect(() => {
    dispatch(fetchSignals())
  }, [dispatch])

  useSignalR(tickers)

  // Add a ticker from search
  const handleAdd = useCallback(async (ticker) => {
    if (tickers.includes(ticker)) {
      setSelected(ticker)
      return
    }

    // Fetch the signal for the new ticker so Redux has it immediately
    try {
      const { data } = await client.get(`/signals/search/${ticker}`)
      if (data.available && data.signal) {
        dispatch(signalReceived({
          ticker: data.signal.ticker,
          compositeScore: data.signal.composite_score,
          label: data.signal.label,
          components: data.signal.components,
        }))
      }
    } catch { }

    setTickers(prev => [...prev, ticker])
    setSelected(ticker)
  }, [tickers, dispatch])

  // Remove a ticker
  const handleRemove = useCallback((ticker) => {
    setTickers(prev => {
      const next = prev.filter(t => t !== ticker)
      if (selected === ticker) setSelected(next[0])
      return next
    })
  }, [selected])

  // Keyboard shortcuts
  useEffect(() => {
    function handleKey(e) {
      if (e.target.tagName === 'INPUT') return
      if (e.key === '/') {
        // Focus the search input
        document.querySelector('input[placeholder="Search ticker…"]')?.focus()
        e.preventDefault()
      }
    }
    window.addEventListener('keydown', handleKey)
    return () => window.removeEventListener('keydown', handleKey)
  }, [])

  return (
    <div className="flex h-screen flex-col bg-void">
      <TickerTape tickers={tickers} />

      <div className="flex items-center justify-between border-b border-hairline px-4 py-2">
        <span className="font-data text-xs tracking-widest text-amber uppercase">
          Institutional Trading System
        </span>
        <div className="flex items-center gap-4 font-data text-xs text-mute">
          <span className="text-hairline">press <kbd className="border border-hairline px-1 text-mute">/</kbd> to search</span>
          <span>{username}</span>
          <button
            onClick={() => { dispatch(logout()); navigate('/login') }}
            className="hover:text-ink"
          >
            Sign out
          </button>
        </div>
      </div>

      <div className="grid min-h-0 flex-1 grid-cols-[200px_1fr_280px]">
        <Watchlist
          tickers={tickers}
          selected={selected}
          onSelect={setSelected}
          onAdd={handleAdd}
          onRemove={handleRemove}
        />
        <CandlestickChart ticker={selected} />
        <div id="ai-signal-panel">
          <SignalPanel ticker={selected} />
        </div>
      </div>

      <PortfolioBar ticker={selected} />
    </div>
  )
}