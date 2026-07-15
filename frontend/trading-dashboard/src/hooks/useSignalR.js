import { useEffect, useRef } from 'react'
import * as signalR from '@microsoft/signalr'
import { useDispatch } from 'react-redux'
import { signalReceived } from '../store/signalsSlice'

/**
 * Subscribes to one or more tickers on the MarketDataHub and pushes
 * incoming "SignalUpdate" events into Redux. The backend's
 * SignalBroadcastService pushes a fresh ensemble signal roughly every
 * 15s; in production this would instead fire on real tick events.
 */
export function useSignalR(tickers) {
  const dispatch = useDispatch()
  const connectionRef = useRef(null)

  useEffect(() => {
    const apiOrigin = import.meta.env.VITE_API_ORIGIN || ''
    const connection = new signalR.HubConnectionBuilder()
      .withUrl(`${apiOrigin}/hubs/market`)
      .withAutomaticReconnect()
      .build()

    connection.on('SignalUpdate', (signal) => {
      dispatch(signalReceived(signal))
    })

    connectionRef.current = connection

    // Track the in-flight start() promise so cleanup can wait for it instead
    // of calling stop() mid-negotiation (which throws under React 18
    // StrictMode's dev-only double-invoke of effects).
    const startPromise = connection
      .start()
      .then(() => {
        tickers.forEach((t) =>
          connection.invoke('Subscribe', t).catch(() => {
            // Expected when this connection is the throwaway instance from
            // React 18 StrictMode's dev-only double-effect-invocation and
            // gets stopped right after connecting -- not a real failure.
          })
        )
      })
      .catch((err) => {
        if (connection.state !== signalR.HubConnectionState.Disconnected) {
          console.error('SignalR connection failed:', err)
        }
      })

    return () => {
      startPromise.finally(() => connection.stop())
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [])

  return connectionRef
}
