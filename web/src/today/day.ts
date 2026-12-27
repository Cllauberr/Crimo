import { useQuery } from '@tanstack/react-query'
import { api, ApiError } from '../api/client'
import type { components } from '../api/schema'

export type Day = components['schemas']['Day']
export type DayAction = components['schemas']['DayAction']

export function useDay() {
  return useQuery({
    queryKey: ['day'],
    queryFn: async ({ signal }) => {
      const { data, error, response } = await api.GET('/api/day', { signal })
      if (!data) throw new ApiError(error, response.status)
      return data
    },
  })
}
