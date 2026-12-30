import { useInfiniteQuery } from '@tanstack/react-query'
import { api, ApiError } from '../api/client'
import type { components } from '../api/schema'
import { refreshInterval } from '../ui/refresh'
import { contactMessagesKey, useSave } from './contacts'

export type Message = components['schemas']['Message']
export type Conversation = components['schemas']['Conversation']

/** Uma mensagem a caminho muda de situação em instantes. */
const sendingInterval = 2_000

export function useMessages(contactId: string) {
  return useInfiniteQuery({
    queryKey: [...contactMessagesKey, contactId],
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
    refetchInterval: ({ state }) =>
      state.data?.pages.some((page) => page.items.some((message) => message.status === 'Queued'))
        ? sendingInterval
        : refreshInterval,
  })
}

/** Responder assume a conversa (RN-008). */
export function useSendMessage(contactId: string) {
  return useSave(
    (body: components['schemas']['MessageSend']) =>
      api.POST('/api/contacts/{contactId}/messages', { params: { path: { contactId } }, body }),
    { refreshesMessages: true },
  )
}

export function useChangeControl(contactId: string) {
  return useSave(
    (body: components['schemas']['ControlChange']) =>
      api.PUT('/api/contacts/{contactId}/control', { params: { path: { contactId } }, body }),
    { refreshesMessages: true },
  )
}
