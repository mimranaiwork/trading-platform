import { useEffect, useState } from 'react'
import client from '../api/client'

export default function PortfolioBar({ ticker }) {
  const [portfolio, setPortfolio] = useState(null)
  const [orderStatus, setOrderStatus] = useState(null)

  useEffect(() => {
    client.get('/portfolio').then(({ data }) => setPortfolio(data)).catch(() => {})
  }, [])

  async function placeOrder(side) {
    setOrderStatus(`Placing ${side} order for ${ticker}…`)
    try {
      await client.post('/orders', { ticker, side, quantity: 10, limitPrice: null })
      setOrderStatus(`${side} order placed for 10 ${ticker}`)
    } catch {
      setOrderStatus('Order failed — check connection to backend')
    }
  }

  // Keyboard shortcuts per spec: B = Buy, S = Sell
  useEffect(() => {
    function handleKey(e) {
      if (e.target.tagName === 'INPUT') return
      if (e.key.toLowerCase() === 'b') placeOrder('BUY')
      if (e.key.toLowerCase() === 's') placeOrder('SELL')
    }
    window.addEventListener('keydown', handleKey)
    return () => window.removeEventListener('keydown', handleKey)
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [ticker])

  return (
    <div className="flex items-center justify-between border-t border-hairline px-4 py-2 font-data text-sm">
      <div className="flex gap-6">
        <Stat label="Cash" value={portfolio ? `$${Number(portfolio.cashBalance).toLocaleString()}` : '—'} />
        <Stat label="Positions" value={portfolio ? portfolio.positions.length : '—'} />
        {orderStatus && <span className="text-amber">{orderStatus}</span>}
      </div>
      <div className="flex gap-2">
        <button
          onClick={() => placeOrder('BUY')}
          className="border border-gain px-3 py-1 text-gain transition-colors hover:bg-gain/10"
        >
          Buy (B)
        </button>
        <button
          onClick={() => placeOrder('SELL')}
          className="border border-loss px-3 py-1 text-loss transition-colors hover:bg-loss/10"
        >
          Sell (S)
        </button>
      </div>
    </div>
  )
}

function Stat({ label, value }) {
  return (
    <div>
      <span className="text-mute">{label}: </span>
      <span className="text-ink">{value}</span>
    </div>
  )
}
