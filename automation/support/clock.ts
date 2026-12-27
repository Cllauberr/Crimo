import { expect, type APIRequestContext } from '@playwright/test'
import { apiUrl } from './app'

const clockUrl = `${apiUrl}/simulation/clock`

/** O relógio da API, que pode estar adiantado. */
export async function getNow(request: APIRequestContext) {
  const response = await request.get(clockUrl)
  expect(response.status()).toBe(200)
  return new Date(((await response.json()) as { now: string }).now)
}

/** Faz o tempo passar para a API. Não volta. */
export async function advanceTo(request: APIRequestContext, moment: Date) {
  const response = await request.put(clockUrl, { data: { now: moment.toISOString() } })
  expect(response.status()).toBe(204)
}

/** Dez da manhã do dia seguinte, em Fortaleza: horário em que o sistema pode escrever. */
export async function advanceToTomorrowMorning(request: APIRequestContext) {
  const tomorrow = (await getNow(request)).getTime() + 24 * 60 * 60 * 1000
  const day = new Intl.DateTimeFormat('sv-SE', { timeZone: 'America/Fortaleza' }).format(tomorrow)
  await advanceTo(request, new Date(`${day}T10:00:00-03:00`))
}
