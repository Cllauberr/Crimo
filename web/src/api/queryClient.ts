import { MutationCache, QueryCache, QueryClient } from '@tanstack/react-query'
import { ApiError, setCsrfToken } from './client'

export const sessionKey = ['session']

export function createQueryClient() {
  const queryClient: QueryClient = new QueryClient({
    queryCache: new QueryCache({ onError: endExpiredSession }),
    mutationCache: new MutationCache({ onError: endExpiredSession }),
    // 'always': sem internet, o pedido falha na hora e a tela avisa. O padrão seria esperar calado
    // e enviar sozinho quando a conexão voltasse.
    defaultOptions: {
      queries: { retry: shouldRetry, networkMode: 'always' },
      mutations: { networkMode: 'always' },
    },
  })

  function endExpiredSession(error: Error) {
    if (error instanceof ApiError && error.status === 401) endSession(queryClient)
  }

  return queryClient
}

/** Volta para a entrada. Quem apaga os dados é `RequireSession`, depois de fechar as telas. */
export function endSession(queryClient: QueryClient) {
  setCsrfToken(undefined)
  queryClient.setQueryData(sessionKey, null)
}

/** Apaga da memória os dados dos clientes. Uma tela ainda aberta pediria tudo de novo. */
export function forgetData(queryClient: QueryClient) {
  queryClient.getMutationCache().clear()
  queryClient.removeQueries({ predicate: (query) => query.queryKey[0] !== sessionKey[0] })
}

/** Repetir só ajuda em falha passageira, e não quando a API recusou o pedido. */
function shouldRetry(failures: number, error: Error) {
  const wasRefused = error instanceof ApiError && error.status >= 400 && error.status < 500
  return failures < 1 && !wasRefused
}
