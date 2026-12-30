import {
  keepPreviousData,
  useInfiniteQuery,
  useMutation,
  useQuery,
  useQueryClient,
} from '@tanstack/react-query'
import { api, ApiError } from '../api/client'
import type { components } from '../api/schema'
import { reactivationKey } from '../reactivation/reactivation'
import { dayKey } from '../today/day'
import { refreshInterval } from '../ui/refresh'
import type { Stage } from './stages'

type Schemas = components['schemas']

export type Contact = Schemas['Contact']
export type NextAction = Schemas['NextAction']
export type Fact = Schemas['Fact']
export type ContactFilter = { search?: string; stage?: Stage }

/** O que aparece no lugar do nome de quem não o informou. */
export const noName = 'Sem nome'

const contactsKey = ['contacts']
export const contactListKey = [...contactsKey, 'list']
const contactDetailKey = [...contactsKey, 'detail']
/** Fica aqui, e não com `useMessages`, porque `useSave` também a usa e `messages.ts` já importa este arquivo. */
export const contactMessagesKey = [...contactsKey, 'messages']

export function useContactList(filter: ContactFilter) {
  return useInfiniteQuery({
    queryKey: [...contactListKey, filter],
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

export function useContactDetail(contactId: string) {
  return useQuery({
    queryKey: [...contactDetailKey, contactId],
    queryFn: ({ signal }) => fetchDetail(contactId, signal),
    // A IA pode parar e chamar o corretor com a ficha aberta.
    refetchInterval: refreshInterval,
  })
}

/** O formulário parte sempre do cadastro atual, e nada o troca durante a digitação. */
export function useContactForEdit(contactId: string) {
  return useQuery({
    queryKey: [...contactsKey, 'edit', contactId],
    queryFn: async ({ signal }) => (await fetchDetail(contactId, signal)).contact,
    gcTime: 0,
    staleTime: Infinity,
  })
}

async function fetchDetail(contactId: string, signal: AbortSignal) {
  const { data, error, response } = await api.GET('/api/contacts/{contactId}', {
    params: { path: { contactId } },
    signal,
  })
  if (!data) throw new ApiError(error, response.status)
  return data
}

export function useCreateContact() {
  return useSave((body: Schemas['ContactCreate']) => api.POST('/api/contacts', { body }))
}

export function useUpdateContact(contactId: string) {
  return useSave((body: Schemas['ContactUpdate']) =>
    api.PATCH('/api/contacts/{contactId}', { params: { path: { contactId } }, body }),
  )
}

/** Não usa useSave: o cadastro deixa de existir, e não há o que atualizar na ficha. */
export function useEraseContact(contactId: string, onErased: () => void) {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: async () => {
      const { error, response } = await api.DELETE('/api/contacts/{contactId}', {
        params: { path: { contactId } },
      })
      // 404: já foi excluído, aqui mesmo sem que a resposta chegasse ou em outro aparelho.
      if (!response.ok && response.status !== 404) throw new ApiError(error, response.status)
    },
    onSuccess: () => {
      // Sai da ficha antes de apagar a cópia dela; aberta, ela pediria de novo um cliente que não existe.
      onErased()
      // O que foi salvo antes também fica guardado, com o nome, o telefone e as mensagens.
      queryClient.getMutationCache().clear()
      queryClient.removeQueries({ predicate: ({ queryKey }) => queryKey.includes(contactId) })
      void queryClient.resetQueries({ queryKey: contactListKey })
      void queryClient.resetQueries({ queryKey: dayKey })
      void queryClient.resetQueries({ queryKey: reactivationKey })
    },
  })
}

export function useChangeStage(contactId: string) {
  return useSave((body: Schemas['StageChange']) =>
    api.PUT('/api/contacts/{contactId}/stage', { params: { path: { contactId } }, body }),
  )
}

export function useRegisterConsent(contactId: string) {
  return useSave((body: Schemas['ConsentChange']) =>
    api.PUT('/api/contacts/{contactId}/consent', { params: { path: { contactId } }, body }),
  )
}

export function useCorrectFact(contactId: string) {
  return useSave(({ id, ...body }: Schemas['FactCorrection'] & { id: string }) =>
    api.PATCH('/api/contacts/{contactId}/facts/{factId}', {
      params: { path: { contactId, factId: id } },
      body,
    }),
  )
}

export function useCreateNextAction(contactId: string) {
  return useSave((body: Schemas['NextActionCreate']) =>
    api.POST('/api/contacts/{contactId}/next-actions', { params: { path: { contactId } }, body }),
  )
}

export function useUpdateNextAction() {
  return useSave(({ id, ...body }: Schemas['NextActionUpdate'] & { id: string }) =>
    api.PATCH('/api/next-actions/{actionId}', { params: { path: { actionId: id } }, body }),
  )
}

type SaveResponse<Saved> = { data?: Saved; error?: unknown; response: Response }

type SaveOptions = {
  /** Para o que muda a conversa: as mensagens são pedidas de novo, mesmo se o pedido falhar. */
  refreshesMessages?: boolean
}

export function useSave<Body, Saved>(
  send: (body: Body) => Promise<SaveResponse<Saved>>,
  { refreshesMessages = false }: SaveOptions = {},
) {
  const queryClient = useQueryClient()
  const refreshMessages = () =>
    refreshesMessages ? queryClient.invalidateQueries({ queryKey: contactMessagesKey }) : undefined
  const refresh = () => {
    // Sem isto, ao voltar para Hoje a ação recém-concluída apareceria até a resposta chegar.
    // Se Hoje já estiver aberta, a lista é pedida de novo.
    void queryClient.resetQueries({ queryKey: dayKey })
    return Promise.all([
      queryClient.invalidateQueries({ queryKey: contactListKey }),
      queryClient.invalidateQueries({ queryKey: contactDetailKey }),
      refreshMessages(),
    ])
  }

  return useMutation({
    mutationFn: async (body: Body) => {
      const { data, error, response } = await send(body)
      if (!data) throw new ApiError(error, response.status)
      return data
    },
    // Esperar a atualização mantém os botões travados até a tela mostrar o resultado.
    onSuccess: refresh,
    onError: async (error) => {
      // 404 e 409: outro aparelho mudou o cadastro, e a tela está desatualizada.
      if (error instanceof ApiError && [404, 409].includes(error.status)) await refresh()
      // Sem resposta, o pedido pode ter chegado. Só a conversa mostra se é preciso enviar de novo.
      else await refreshMessages()
    },
  })
}
