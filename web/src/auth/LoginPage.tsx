import { useState, type FormEvent } from 'react'
import { Navigate, useLocation, type Location } from 'react-router'
import { describeError } from '../api/client'
import { paths } from '../paths'
import { ErrorMessage } from '../ui/ErrorMessage'
import { Field } from '../ui/Field'
import { primaryButton } from '../ui/styles'
import { useLogin, useSession, useSessionExpired } from './session'

export function LoginPage() {
  const session = useSession()
  const sessionExpired = useSessionExpired()
  const login = useLogin()
  const location = useLocation()
  const [showPassword, setShowPassword] = useState(false)

  if (session.data) {
    const from = (location.state as { from?: Location } | null)?.from
    return <Navigate to={from ?? paths.today} replace />
  }

  const problem = login.error && describeError(login.error)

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

      {/* Depois da primeira tentativa, o que importa é a resposta dela. */}
      {sessionExpired && login.isIdle && (
        <p role="alert" className="rounded-lg bg-amber-50 p-3 text-amber-900">
          Sua sessão terminou. Entre de novo para continuar.
        </p>
      )}

      <form onSubmit={handleSubmit} className="flex flex-col gap-5">
        <Field
          label="E-mail"
          name="email"
          type="email"
          autoComplete="username"
          required
          maxLength={256}
          error={problem?.fields.email?.[0]}
        />
        <Field
          label="Senha"
          name="password"
          type={showPassword ? 'text' : 'password'}
          autoComplete="current-password"
          autoCapitalize="none"
          spellCheck={false}
          required
          maxLength={256}
          error={problem?.fields.password?.[0]}
          action={
            <button
              type="button"
              aria-pressed={showPassword}
              onClick={() => setShowPassword(!showPassword)}
              className="-my-3 min-h-11 px-2 text-sm font-medium text-teal-700 underline"
            >
              Mostrar senha
            </button>
          }
        />

        {login.error && <ErrorMessage error={login.error} takesFocus />}

        <button type="submit" disabled={login.isPending} className={primaryButton}>
          {login.isPending ? 'Entrando…' : 'Entrar'}
        </button>
      </form>
    </main>
  )
}
