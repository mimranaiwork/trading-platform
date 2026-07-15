import { createSlice, createAsyncThunk } from '@reduxjs/toolkit'
import client from '../api/client'

export const fetchSignals = createAsyncThunk('signals/fetchAll', async () => {
  const { data } = await client.get('/signals')
  return data
})

const signalsSlice = createSlice({
  name: 'signals',
  initialState: {
    byTicker: {},   // ticker -> { ticker, compositeScore, label, components }
    status: 'idle',
  },
  reducers: {
    signalReceived(state, action) {
      const signal = action.payload
      state.byTicker[signal.ticker] = signal
    },
  },
  extraReducers: (builder) => {
    builder
      .addCase(fetchSignals.pending, (state) => { state.status = 'loading' })
      .addCase(fetchSignals.fulfilled, (state, action) => {
        state.status = 'idle'
        for (const signal of action.payload) {
          state.byTicker[signal.ticker] = signal
        }
      })
      .addCase(fetchSignals.rejected, (state) => { state.status = 'failed' })
  },
})

export const { signalReceived } = signalsSlice.actions
export default signalsSlice.reducer
