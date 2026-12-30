import { useQueryClient } from '@tanstack/react-query'
import { useEffect } from 'react'
import { Navigate, Outlet, useLocation } from 'react-router'
import { forgetData } from '../api/queryClient'
import { paths } from '../paths'
import { ErrorMessage } from '../ui/ErrorMessage'
import { useSession } from './session'

/** Sem login, nenhuma tela abre (RF-022). */
export function RequireSession() {
  const session = useSession()
  const location = useLocation()
  const queryClient = useQueryClient()
  const isLoggedOut = session.data === null

  useEffect(() => {
    if (isLoggedOut) forgetData(queryClient)
  }, [isLoggedOut, queryClient])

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
        <ErrorMessage error={session.error} onRetry={() => session.refetch()} />
      </main>
    )
  }

  if (!session.data) {
    return <Navigate to={paths.login} replace state={{ from: location }} />
  }

  return <Outlet />
}
