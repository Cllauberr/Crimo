import { useInfiniteQuery, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api, ApiError } from '../api/client'
import type { components } from '../api/schema'
import { refreshInterval } from '../ui/refresh'

export type Candidate = components['schemas']['Candidate']
export type Batch = components['schemas']['Batch']

const reactivationKey = ['reactivation']

/** O mesmo limite da API: lotes pequenos protegem o número do corretor. */
export const maxBatchSize = 20

export function useCandidates(consent: 'Granted' | 'Unknown') {
  return useInfiniteQuery({
    queryKey: [...reactivationKey, 'candidates', consent],
    queryFn: async ({ pageParam, signal }) => {
      const { data, error, response } = await api.GET('/api/reactivation/candidates', {
        params: { query: { consent, cursor: pageParam } },
        signal,
      })
      if (!data) throw new ApiError(error, response.status)
      return data
    },
    initialPageParam: undefined as string | undefined,
    getNextPageParam: (page) => page.nextCursor ?? undefined,
  })
}

/** Nulo quando nenhum lote foi iniciado. */
export function useLatestBatch() {
  return useQuery({
    queryKey: [...reactivationKey, 'batch'],
    queryFn: async ({ signal }) => {
      const { data, error, response } = await api.GET('/api/reactivation/batches/latest', {
        signal,
      })
      if (response.status === 204) return null
      if (!data) throw new ApiError(error, response.status)
      return data
    },
    refetchInterval: ({ state }) => (state.data?.status === 'Sending' ? refreshInterval : false),
  })
}

export type StartBatch = ReturnType<typeof useStartBatch>

export function useStartBatch() {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: async (contactIds: string[]) => {
      const { data, error, response } = await api.POST('/api/reactivation/batches', {
        body: { contactIds },
      })
      if (!data) throw new ApiError(error, response.status)
      return data
    },
    // Também depois de um erro: sem resposta, o lote pode ter começado, e a lista mostra se começou.
    onSettled: () => queryClient.invalidateQueries({ queryKey: reactivationKey }),
  })
}
