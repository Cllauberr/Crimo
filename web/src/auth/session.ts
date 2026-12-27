import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api, ApiError, setCsrfToken } from '../api/client'
import type { components } from '../api/schema'

export type Session = components['schemas']['Session']
type Credentials = components['schemas']['LoginRequest']

const sessionKey = ['session']

/** `null` quer dizer que ninguém entrou; erro quer dizer que não deu para saber. */
export function useSession() {
  return useQuery({ queryKey: sessionKey, queryFn: fetchSession, staleTime: Infinity })
}

export function useLogin() {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: login,
    onSuccess: async (session) => {
      // Uma conferência feita antes do login pode responder só agora, dizendo que ninguém entrou.
      await queryClient.cancelQueries({ queryKey: sessionKey })
      queryClient.setQueryData(sessionKey, session)
    },
  })
}

export function useLogout() {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: logout,
    onSuccess: () => {
      // Nada do corretor pode continuar na memória depois de sair.
      queryClient.removeQueries({ predicate: (query) => query.queryKey[0] !== sessionKey[0] })
      queryClient.setQueryData(sessionKey, null)
    },
  })
}

async function fetchSession(): Promise<Session | null> {
  const { data, error, response } = await api.GET('/api/auth/me')

  if (response.status === 401) return null
  if (!data) throw new ApiError(error)

  setCsrfToken(data.csrfToken)
  return data
}

async function login(credentials: Credentials): Promise<Session> {
  const { data, error } = await api.POST('/api/auth/login', { body: credentials })

  if (!data) throw new ApiError(error)

  setCsrfToken(data.csrfToken)
  return data
}

async function logout() {
  const { error, response } = await api.POST('/api/auth/logout')

  // 401: a sessão já tinha acabado, que é o resultado desejado.
  if (!response.ok && response.status !== 401) throw new ApiError(error)

  setCsrfToken(undefined)
}
