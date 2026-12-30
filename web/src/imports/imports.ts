import { useMutation, useQueryClient } from '@tanstack/react-query'
import { api, ApiError } from '../api/client'
import type { components } from '../api/schema'
import { contactListKey } from '../contacts/contacts'
import { reactivationKey } from '../reactivation/reactivation'
import { dayKey } from '../today/day'
import type { ListRow } from './parseList'

type ImportResult = components['schemas']['ImportResult']

/** O limite da API para cada pedido. */
export const maxContacts = 500

export function useImportContacts() {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: async (rows: ListRow[]) => {
      const { data, error, response } = await api.POST('/api/contacts/import', {
        body: { contacts: rows.map(({ name, phone, source }) => ({ name, phone, source })) },
      })
      if (!data) throw new ApiError(error, response.status)
      return data
    },
    // A lista tem nomes e telefones, e não fica na memória depois de sair da tela.
    gcTime: 0,
    // Também no erro: a lista pode ter entrado sem que a resposta chegasse.
    onSettled: () => {
      void queryClient.resetQueries({ queryKey: contactListKey })
      void queryClient.resetQueries({ queryKey: dayKey })
      void queryClient.resetQueries({ queryKey: reactivationKey })
    },
  })
}

/** Sem uma recusa clara da API, não dá para saber se a lista entrou. */
export function mayHaveEntered(error: Error) {
  return !(error instanceof ApiError && error.status >= 400 && error.status < 500)
}

/** Liga cada frase da API à linha da lista original. A que não dá para ligar fica como veio. */
export function findFailures(rows: ListRow[], { invalid }: ImportResult) {
  const failures: ListRow[] = []
  const otherFailures: string[] = []

  for (const phrase of invalid) {
    const [, position, problem] = /^Linha (\d+): (.*)$/s.exec(phrase) ?? []
    const row = rows[Number(position) - 1]
    if (row) failures.push({ ...row, problem })
    else otherFailures.push(phrase)
  }

  return { failures, otherFailures }
}
