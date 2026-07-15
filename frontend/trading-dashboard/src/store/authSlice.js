import { createSlice, createAsyncThunk } from '@reduxjs/toolkit'
import client from '../api/client'

export const login = createAsyncThunk('auth/login', async ({ username, password }) => {
  const { data } = await client.post('/auth/login', { username, password })
  return data
})

export const register = createAsyncThunk('auth/register', async ({ username, password }) => {
  const { data } = await client.post('/auth/register', { username, password })
  return data
})

const storedToken = localStorage.getItem('token')

const authSlice = createSlice({
  name: 'auth',
  initialState: {
    token: storedToken || null,
    username: localStorage.getItem('username') || null,
    status: 'idle', // idle | loading | failed
    error: null,
  },
  reducers: {
    logout(state) {
      state.token = null
      state.username = null
      localStorage.removeItem('token')
      localStorage.removeItem('username')
    },
  },
  extraReducers: (builder) => {
    builder
      .addMatcher(
        (action) => [login.pending.type, register.pending.type].includes(action.type),
        (state) => { state.status = 'loading'; state.error = null }
      )
      .addMatcher(
        (action) => [login.fulfilled.type, register.fulfilled.type].includes(action.type),
        (state, action) => {
          state.status = 'idle'
          state.token = action.payload.token
          state.username = action.payload.username
          localStorage.setItem('token', action.payload.token)
          localStorage.setItem('username', action.payload.username)
        }
      )
      .addMatcher(
        (action) => [login.rejected.type, register.rejected.type].includes(action.type),
        (state, action) => {
          state.status = 'failed'
          state.error = action.error.message || 'Authentication failed'
        }
      )
  },
})

export const { logout } = authSlice.actions
export default authSlice.reducer
