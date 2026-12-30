import { useQuery } from '@tanstack/react-query'
import { api, ApiError } from '../api/client'
import type { components } from '../api/schema'

export type PilotReport = components['schemas']['PilotReport']

const pilotReportKey = ['pilot-report']

export function usePilotReport() {
  return useQuery({
    queryKey: pilotReportKey,
    queryFn: async ({ signal }) => {
      const { data, error, response } = await api.GET('/api/reports/pilot', { signal })
      if (!data) throw new ApiError(error, response.status)
      return data
    },
    // Ao abrir de novo, espera os números atuais em vez de mostrar os antigos.
    gcTime: 0,
  })
}
