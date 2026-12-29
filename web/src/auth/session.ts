import { skipToken, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api, ApiError, setCsrfToken } from '../api/client'
import { endSession, sessionExpiredKey, sessionKey } from '../api/queryClient'
import type { components } from '../api/schema'

export type Session = components['schemas']['Session']
type Credentials = components['schemas']['LoginRequest']

/** `null` quer dizer que ninguém entrou; erro quer dizer que não deu para saber. */
export function useSession() {
  return useQuery({ queryKey: sessionKey, queryFn: fetchSession, staleTime: Infinity })
}

/** A sessão caiu com o sistema aberto, sem o corretor sair. */
export function useSessionExpired() {
  return useQuery<boolean>({ queryKey: sessionExpiredKey, queryFn: skipToken }).data === true
}

export function useLogin() {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: login,
    gcTime: 0, // Não guarda a senha depois de entrar.
    onSuccess: async (session) => {
      // Uma conferência feita antes do login pode responder só agora, dizendo que ninguém entrou.
      await queryClient.cancelQueries({ queryKey: sessionKey })
      queryClient.setQueryData(sessionKey, session)
      queryClient.setQueryData(sessionExpiredKey, false)
    },
  })
}

export function useLogout() {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: logout,
    onSuccess: () => endSession(queryClient),
  })
}

async function fetchSession(): Promise<Session | null> {
  const { data, error, response } = await api.GET('/api/auth/me')

  if (response.status === 401) return null
  if (!data) throw new ApiError(error, response.status)

  setCsrfToken(data.csrfToken)
  return data
}

async function login(credentials: Credentials): Promise<Session> {
  const { data, error, response } = await api.POST('/api/auth/login', { body: credentials })

  if (!data) throw new ApiError(error, response.status)

  setCsrfToken(data.csrfToken)
  return data
}

async function logout() {
  const { error, response } = await api.POST('/api/auth/logout')

  // 401: a sessão já tinha acabado, que é o resultado desejado.
  if (!response.ok && response.status !== 401) throw new ApiError(error, response.status)
}
