import { configureStore } from '@reduxjs/toolkit'
import authReducer from './authSlice'
import signalsReducer from './signalsSlice'

export const store = configureStore({
  reducer: {
    auth: authReducer,
    signals: signalsReducer,
  },
})
