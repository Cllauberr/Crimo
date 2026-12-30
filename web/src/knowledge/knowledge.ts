import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api, ApiError } from '../api/client'
import type { components } from '../api/schema'

type Schemas = components['schemas']

export type Property = Schemas['Property']
export type PropertyInput = Schemas['PropertyInput']
export type Faq = Schemas['Faq']
export type FaqInput = Schemas['FaqInput']

type ApiResult<Data> = { data?: Data; error?: unknown; response: Response }

const propertiesKey = ['properties']
const propertyListKey = [...propertiesKey, 'list']
const faqsKey = ['faqs']
const faqListKey = [...faqsKey, 'list']

export function useProperties() {
  return useQuery({ queryKey: propertyListKey, queryFn: fetchProperties })
}

export function usePropertyForEdit(propertyId: string | undefined) {
  return useItemForEdit(propertiesKey, fetchProperties, propertyId)
}

export function useSaveProperty(propertyId: string | undefined) {
  return useSave(propertyListKey, (body: PropertyInput) =>
    propertyId
      ? api.PUT('/api/properties/{propertyId}', { params: { path: { propertyId } }, body })
      : api.POST('/api/properties', { body }),
  )
}

export function useFaqs() {
  return useQuery({ queryKey: faqListKey, queryFn: fetchFaqs })
}

export function useFaqForEdit(faqId: string | undefined) {
  return useItemForEdit(faqsKey, fetchFaqs, faqId)
}

export function useSaveFaq(faqId: string | undefined) {
  return useSave(faqListKey, (body: FaqInput) =>
    faqId
      ? api.PUT('/api/faqs/{faqId}', { params: { path: { faqId } }, body })
      : api.POST('/api/faqs', { body }),
  )
}

async function fetchProperties({ signal }: { signal: AbortSignal }) {
  return dataOf(await api.GET('/api/properties', { signal })).items
}

async function fetchFaqs({ signal }: { signal: AbortSignal }) {
  return dataOf(await api.GET('/api/faqs', { signal })).items
}

/** O formulário parte sempre do cadastro atual, e nada o troca durante a digitação. */
function useItemForEdit<Item extends { id: string }>(
  itemsKey: string[],
  fetchItems: (context: { signal: AbortSignal }) => Promise<Item[]>,
  id: string | undefined,
) {
  return useQuery({
    queryKey: [...itemsKey, 'edit', id],
    queryFn: async (context) => {
      const item = (await fetchItems(context)).find((candidate) => candidate.id === id)
      if (!item) throw new ApiError({ title: 'Não encontrado.' }, 404)
      return item
    },
    enabled: id !== undefined,
    gcTime: 0,
    staleTime: Infinity,
  })
}

function useSave<Body, Saved>(listKey: string[], send: (body: Body) => Promise<ApiResult<Saved>>) {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: async (body: Body) => dataOf(await send(body)),
    // Sem isto, a lista mostraria o valor antigo até a resposta chegar.
    onSuccess: () => void queryClient.resetQueries({ queryKey: listKey }),
  })
}

function dataOf<Data>({ data, error, response }: ApiResult<Data>) {
  if (!data) throw new ApiError(error, response.status)
  return data
}
