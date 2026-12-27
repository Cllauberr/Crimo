import { useInfiniteQuery } from '@tanstack/react-query'
import { api, ApiError } from '../api/client'
import type { components } from '../api/schema'

export type Message = components['schemas']['Message']

export function useMessages(contactId: string) {
  return useInfiniteQuery({
    queryKey: ['contacts', 'messages', contactId],
    queryFn: async ({ pageParam, signal }) => {
      const { data, error, response } = await api.GET('/api/contacts/{contactId}/messages', {
        params: { path: { contactId }, query: { cursor: pageParam } },
        signal,
      })
      if (!data) throw new ApiError(error, response.status)
      return data
    },
    initialPageParam: undefined as string | undefined,
    getNextPageParam: (page) => page.nextCursor ?? undefined,
  })
}
