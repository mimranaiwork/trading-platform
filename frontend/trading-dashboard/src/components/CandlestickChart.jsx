import { useEffect, useRef, useState } from 'react'
import {
  createChart, CandlestickSeries, LineSeries,
  ColorType, CrosshairMode, LineStyle,
} from 'lightweight-charts'
import client from '../api/client'

const PANEL_BG = '#12151A'
const GRID = '#1B1F26'
const INK = '#E4E7EB'
const MUTE = '#6B7785'
const AMBER = '#FF9F0A'
const GAIN = '#1FD67A'
const LOSS = '#FF4D4D'

export default function CandlestickChart({ ticker }) {
  const containerRef = useRef(null)
  const chartRef = useRef(null)
  const [showMA, setShowMA] = useState(true)
  const [showBB, setShowBB] = useState(true)
  const [candles, setCandles] = useState([])
  const [error, setError] = useState(null)

  // Fetch candle data whenever the selected ticker changes
  useEffect(() => {
    let cancelled = false
    client
      .get(`/market/candles/${ticker}`, { params: { limit: 180 } })
      .then(({ data }) => { if (!cancelled) { setCandles(data); setError(null) } })
      .catch(() => { if (!cancelled) setError('Could not load candles for ' + ticker) })
    return () => { cancelled = true }
  }, [ticker])

  // Build the chart once per mount
  useEffect(() => {
    if (!containerRef.current) return

    const chart = createChart(containerRef.current, {
      layout: { background: { type: ColorType.Solid, color: PANEL_BG }, textColor: MUTE },
      grid: { vertLines: { color: GRID }, horzLines: { color: GRID } },
      crosshair: { mode: CrosshairMode.Normal },
      timeScale: { borderColor: GRID, timeVisible: false },
      rightPriceScale: { borderColor: GRID },
      autoSize: true,
    })

    const candleSeries = chart.addSeries(CandlestickSeries, {
      upColor: GAIN, downColor: LOSS, borderVisible: false,
      wickUpColor: GAIN, wickDownColor: LOSS,
    })

    const sma10Series = chart.addSeries(LineSeries, { color: AMBER, lineWidth: 1, priceLineVisible: false })
    const sma50Series = chart.addSeries(LineSeries, { color: INK, lineWidth: 1, priceLineVisible: false })
    const bbUpperSeries = chart.addSeries(LineSeries, {
      color: MUTE, lineWidth: 1, lineStyle: LineStyle.Dotted, priceLineVisible: false,
    })
    const bbLowerSeries = chart.addSeries(LineSeries, {
      color: MUTE, lineWidth: 1, lineStyle: LineStyle.Dotted, priceLineVisible: false,
    })

    chartRef.current = { chart, candleSeries, sma10Series, sma50Series, bbUpperSeries, bbLowerSeries }

    return () => chart.remove()
  }, [])

  // Push data into the series whenever candles or overlay toggles change
  useEffect(() => {
    const refs = chartRef.current
    if (!refs || candles.length === 0) return

    const toTime = (d) => d // YYYY-MM-DD strings are accepted directly

    refs.candleSeries.setData(
      candles.map((c) => ({ time: toTime(c.date), open: c.open, high: c.high, low: c.low, close: c.close }))
    )

    refs.sma10Series.setData(showMA ? candles.map((c) => ({ time: toTime(c.date), value: c.sma_10 })) : [])
    refs.sma50Series.setData(showMA ? candles.map((c) => ({ time: toTime(c.date), value: c.sma_50 })) : [])
    refs.bbUpperSeries.setData(showBB ? candles.map((c) => ({ time: toTime(c.date), value: c.bb_upper })) : [])
    refs.bbLowerSeries.setData(showBB ? candles.map((c) => ({ time: toTime(c.date), value: c.bb_lower })) : [])

    refs.chart.timeScale().fitContent()
  }, [candles, showMA, showBB])

  return (
    <div className="flex h-full flex-col">
      <div className="flex items-center justify-between border-b border-hairline px-3 py-2">
        <span className="font-data text-sm text-ink">{ticker} <span className="text-mute">· 1D</span></span>
        <div className="flex gap-3 text-xs font-data">
          <ToggleChip label="SMA 10/50" active={showMA} onClick={() => setShowMA((v) => !v)} color={AMBER} />
          <ToggleChip label="BBANDS" active={showBB} onClick={() => setShowBB((v) => !v)} color={MUTE} />
        </div>
      </div>
      {error && <div className="px-3 py-2 text-xs text-loss font-data">{error}</div>}
      <div ref={containerRef} className="min-h-0 flex-1" />
    </div>
  )
}

function ToggleChip({ label, active, onClick, color }) {
  return (
    <button
      onClick={onClick}
      className="flex items-center gap-1.5 border px-2 py-0.5 transition-colors"
      style={{
        borderColor: active ? color : '#232830',
        color: active ? color : '#6B7785',
      }}
    >
      <span className="inline-block h-1.5 w-1.5" style={{ background: active ? color : '#374049' }} />
      {label}
    </button>
  )
}
