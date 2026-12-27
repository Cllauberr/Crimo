import { useState, type FormEvent } from 'react'
import { Navigate, useLocation, type Location } from 'react-router'
import { describeError } from '../api/client'
import { useLogin, useSession } from './session'

const inputStyle =
  'min-h-12 w-full rounded-lg border border-stone-400 bg-white px-3 text-base aria-invalid:border-red-700'

export function LoginPage() {
  const session = useSession()
  const login = useLogin()
  const location = useLocation()
  const [showPassword, setShowPassword] = useState(false)

  if (session.data) {
    const from = (location.state as { from?: Location } | null)?.from
    return <Navigate to={from ?? '/hoje'} replace />
  }

  const problem = login.error && describeError(login.error)
  const emailError = problem?.fields.email?.[0]
  const passwordError = problem?.fields.password?.[0]

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const form = new FormData(event.currentTarget)
    login.mutate({ email: String(form.get('email')), password: String(form.get('password')) })
  }

  return (
    <main className="mx-auto flex min-h-dvh max-w-sm flex-col justify-center gap-8 p-6">
      <header>
        <h1 className="text-3xl font-bold text-teal-700">crimo</h1>
        <p className="mt-1 text-stone-600">Entre para ver seus clientes.</p>
      </header>

      <form onSubmit={handleSubmit} className="flex flex-col gap-5">
        <div className="flex flex-col gap-1">
          <label htmlFor="email" className="font-medium">
            E-mail
          </label>
          <input
            id="email"
            name="email"
            type="email"
            autoComplete="username"
            required
            maxLength={256}
            aria-invalid={emailError ? true : undefined}
            aria-describedby={emailError ? 'email-error' : undefined}
            className={inputStyle}
          />
          {emailError && (
            <p id="email-error" className="text-sm text-red-700">
              {emailError}
            </p>
          )}
        </div>

        <div className="flex flex-col gap-1">
          <div className="flex items-center justify-between">
            <label htmlFor="password" className="font-medium">
              Senha
            </label>
            <button
              type="button"
              aria-pressed={showPassword}
              onClick={() => setShowPassword(!showPassword)}
              className="-my-3 min-h-11 px-2 text-sm font-medium text-teal-700 underline"
            >
              Mostrar senha
            </button>
          </div>
          <input
            id="password"
            name="password"
            type={showPassword ? 'text' : 'password'}
            autoComplete="current-password"
            autoCapitalize="none"
            spellCheck={false}
            required
            maxLength={256}
            aria-invalid={passwordError ? true : undefined}
            aria-describedby={passwordError ? 'password-error' : undefined}
            className={inputStyle}
          />
          {passwordError && (
            <p id="password-error" className="text-sm text-red-700">
              {passwordError}
            </p>
          )}
        </div>

        {problem && (
          <div role="alert" className="rounded-lg bg-red-50 p-3 text-red-800">
            <p className="font-medium">{problem.title}</p>
            {problem.detail && <p className="mt-1 text-sm">{problem.detail}</p>}
          </div>
        )}

        <button
          type="submit"
          disabled={login.isPending}
          className="min-h-12 rounded-lg bg-teal-700 font-semibold text-white disabled:opacity-60"
        >
          {login.isPending ? 'Entrando…' : 'Entrar'}
        </button>
      </form>
    </main>
  )
}
