import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api, ApiError } from '../api/client'
import type { components } from '../api/schema'

const queryKey = ['settings', 'ai']

export function useAiSettings() {
  return useQuery({
    queryKey,
    queryFn: async ({ signal }) => {
      const { data, error, response } = await api.GET('/api/settings/ai', { signal })
      if (!data) throw new ApiError(error, response.status)
      return data
    },
  })
}

export function useUpdateAiSettings() {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: async (body: components['schemas']['AiSettings']) => {
      const { data, error, response } = await api.PUT('/api/settings/ai', { body })
      if (!data) throw new ApiError(error, response.status)
      return data
    },
    onSuccess: async (settings) => {
      // Uma leitura que já estava a caminho traria o valor antigo.
      await queryClient.cancelQueries({ queryKey })
      queryClient.setQueryData(queryKey, settings)
    },
  })
}
