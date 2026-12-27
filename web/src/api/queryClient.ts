import { QueryClient } from '@tanstack/react-query'

export function createQueryClient() {
  // 'always': sem internet, o pedido falha na hora e a tela avisa. O padrão seria esperar calado
  // e enviar sozinho quando a conexão voltasse.
  return new QueryClient({
    defaultOptions: {
      queries: { retry: 1, networkMode: 'always' },
      mutations: { networkMode: 'always' },
    },
  })
}
