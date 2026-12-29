import { MutationCache, QueryCache, QueryClient } from '@tanstack/react-query'
import { ApiError, setCsrfToken } from './client'

export const sessionKey = ['session']
/** Verdadeiro quando a sessão caiu com o sistema aberto. Só na memória: não diz o motivo. */
export const sessionExpiredKey = [...sessionKey, 'expired']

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
    if (!(error instanceof ApiError) || error.status !== 401) return
    // Senha errada também é 401, e vários pedidos podem ser recusados juntos: só conta o primeiro
    // que encontra a sessão aberta.
    const wasOpen = Boolean(queryClient.getQueryData(sessionKey))
    closeSession(queryClient)
    if (wasOpen) queryClient.setQueryData(sessionExpiredKey, true)
  }

  return queryClient
}

/** O corretor saiu. Outro pedido pode ter sido recusado antes de a saída ser confirmada. */
export function endSession(queryClient: QueryClient) {
  closeSession(queryClient)
  queryClient.setQueryData(sessionExpiredKey, false)
}

/** Volta para a entrada. Quem apaga os dados é `RequireSession`, depois de fechar as telas. */
function closeSession(queryClient: QueryClient) {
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
