import {
  keepPreviousData,
  useInfiniteQuery,
  useMutation,
  useQuery,
  useQueryClient,
} from '@tanstack/react-query'
import { api, ApiError } from '../api/client'
import type { components } from '../api/schema'
import type { Stage } from './stages'

export type Contact = components['schemas']['Contact']
type ContactCreate = components['schemas']['ContactCreate']
type ContactUpdate = components['schemas']['ContactUpdate']
export type ContactFilter = { search?: string; stage?: Stage }

export function useContactList(filter: ContactFilter) {
  return useInfiniteQuery({
    queryKey: ['contacts', 'list', filter],
    queryFn: async ({ pageParam, signal }) => {
      const { data, error, response } = await api.GET('/api/contacts', {
        params: { query: { ...filter, cursor: pageParam } },
        signal,
      })
      if (!data) throw new ApiError(error, response.status)
      return data
    },
    initialPageParam: undefined as string | undefined,
    getNextPageParam: (page) => page.nextCursor ?? undefined,
    // Mantém a lista anterior na tela enquanto a nova busca não responde.
    placeholderData: keepPreviousData,
  })
}

export function useContact(contactId: string) {
  return useQuery({
    queryKey: ['contacts', 'detail', contactId],
    queryFn: async ({ signal }) => {
      const { data, error, response } = await api.GET('/api/contacts/{contactId}', {
        params: { path: { contactId } },
        signal,
      })
      if (!data) throw new ApiError(error, response.status)
      return data.contact
    },
    // O formulário parte sempre do cadastro atual, e nada o troca durante a digitação.
    gcTime: 0,
    staleTime: Infinity,
  })
}

export function useCreateContact() {
  return useSave((body: ContactCreate) => api.POST('/api/contacts', { body }))
}

export function useUpdateContact(contactId: string) {
  return useSave((body: ContactUpdate) =>
    api.PATCH('/api/contacts/{contactId}', { params: { path: { contactId } }, body }),
  )
}

type SaveResponse = { data?: Contact; error?: unknown; response: Response }

function useSave<Body>(send: (body: Body) => Promise<SaveResponse>) {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: async (body: Body) => {
      const { data, error, response } = await send(body)
      if (!data) throw new ApiError(error, response.status)
      return data
    },
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['contacts', 'list'] }),
  })
}
