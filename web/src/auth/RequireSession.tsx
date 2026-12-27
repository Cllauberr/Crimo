import { Navigate, Outlet, useLocation } from 'react-router'
import { describeError } from '../api/client'
import { useSession } from './session'

/** Sem login, nenhuma tela abre (RF-022). */
export function RequireSession() {
  const session = useSession()
  const location = useLocation()

  if (session.isPending) {
    return (
      <p role="status" className="p-6 text-center text-stone-600">
        Carregando…
      </p>
    )
  }

  if (session.isError) {
    return (
      <main className="flex min-h-dvh flex-col items-center justify-center gap-4 p-6 text-center">
        <p role="alert">{describeError(session.error).title}</p>
        <button
          type="button"
          onClick={() => session.refetch()}
          className="min-h-12 rounded-lg bg-teal-700 px-6 font-semibold text-white"
        >
          Tentar de novo
        </button>
      </main>
    )
  }

  if (!session.data) {
    return <Navigate to="/entrar" replace state={{ from: location }} />
  }

  return <Outlet />
}
