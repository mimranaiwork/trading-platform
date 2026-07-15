import { useState } from 'react'
import { useDispatch, useSelector } from 'react-redux'
import { useNavigate } from 'react-router-dom'
import { login, register } from '../store/authSlice'

export default function Login() {
  const [username, setUsername] = useState('')
  const [password, setPassword] = useState('')
  const [mode, setMode] = useState('login') // login | register
  const dispatch = useDispatch()
  const navigate = useNavigate()
  const { status, error } = useSelector((s) => s.auth)

  async function handleSubmit(e) {
    e.preventDefault()
    const action = mode === 'login' ? login : register
    const result = await dispatch(action({ username, password }))
    if (!result.error) navigate('/dashboard')
  }

  return (
    <div className="flex min-h-screen items-center justify-center bg-void">
      <div className="w-full max-w-sm border border-hairline bg-panel p-8">
        <div className="mb-1 font-data text-xs tracking-widest text-amber uppercase">
          Institutional Trading System
        </div>
        <h1 className="mb-6 font-display text-xl font-semibold text-ink">
          {mode === 'login' ? 'Sign in to your desk' : 'Create a trading account'}
        </h1>

        <form onSubmit={handleSubmit} className="space-y-4">
          <Field label="Username" value={username} onChange={setUsername} autoFocus />
          <Field label="Password" value={password} onChange={setPassword} type="password" />

          {error && <p className="font-data text-xs text-loss">{error}</p>}

          <button
            type="submit"
            disabled={status === 'loading'}
            className="w-full border border-amber py-2 font-data text-sm text-amber transition-colors hover:bg-amber/10 disabled:opacity-50"
          >
            {status === 'loading' ? 'Working…' : mode === 'login' ? 'Sign in' : 'Create account'}
          </button>
        </form>

        <button
          onClick={() => setMode(mode === 'login' ? 'register' : 'login')}
          className="mt-4 font-data text-xs text-mute underline-offset-2 hover:text-ink hover:underline"
        >
          {mode === 'login' ? "No account? Register" : 'Have an account? Sign in'}
        </button>
      </div>
    </div>
  )
}

function Field({ label, value, onChange, type = 'text', autoFocus }) {
  return (
    <label className="block">
      <span className="mb-1 block text-xs tracking-wider text-mute uppercase">{label}</span>
      <input
        type={type}
        value={value}
        autoFocus={autoFocus}
        onChange={(e) => onChange(e.target.value)}
        className="w-full border border-hairline bg-void px-3 py-2 font-data text-sm text-ink outline-none focus:border-amber"
        required
      />
    </label>
  )
}
