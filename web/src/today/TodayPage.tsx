import { useLogout, useSession } from '../auth/session'
import { ErrorMessage } from '../ui/ErrorMessage'

export function TodayPage() {
  const session = useSession()
  const logout = useLogout()

  return (
    <main className="flex flex-col gap-4 p-4">
      <header className="flex items-center justify-between gap-4">
        <h1 className="text-2xl font-bold">Hoje</h1>
        <button
          type="button"
          onClick={() => logout.mutate()}
          disabled={logout.isPending}
          className="min-h-11 px-2 font-medium text-teal-700 underline"
        >
          Sair
        </button>
      </header>
      {logout.error && <ErrorMessage error={logout.error} />}
      <p>Olá, {session.data?.name}. A lista do dia ainda está em construção.</p>
    </main>
  )
}
