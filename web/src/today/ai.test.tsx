import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, expect, test, vi } from 'vitest'
import { loggedIn, openApp } from '../test-app'

const failure = () => Response.json({ title: 'Erro', status: 500 }, { status: 500 })

// Só o relógio é simulado: as esperas da tela continuam de verdade.
beforeEach(() => void vi.useFakeTimers({ toFake: ['performance'] }))
afterEach(() => void vi.useRealTimers())

/** Logo depois que o botão muda, ele ignora os toques. */
const waitForButton = () => vi.advanceTimersByTime(800)

test('desliga e liga a IA em Hoje, sem perder o foco do botão', async () => {
  let isEnabled = true
  const { requests } = openApp('/hoje', {
    'GET /api/auth/me': loggedIn,
    'GET /api/settings/ai': () => Response.json({ isEnabled }),
    'PUT /api/settings/ai': async (request) => {
      isEnabled = ((await request.json()) as { isEnabled: boolean }).isEnabled
      return Response.json({ isEnabled })
    },
  })
  expect(await screen.findByText('IA ligada.')).toBeVisible()
  waitForButton()

  await userEvent.click(screen.getByRole('button', { name: 'Desligar IA' }))

  expect(await screen.findByText('IA desligada.')).toBeVisible()
  expect(await requests.find((request) => request.method === 'PUT')!.json()).toEqual({
    isEnabled: false,
  })
  const turnOn = screen.getByRole('button', { name: 'Ligar IA' })
  expect(turnOn).toHaveFocus()
  waitForButton()
  await userEvent.click(turnOn)
  expect(await screen.findByText('IA ligada.')).toBeVisible()
})

test('se não der para desligar, a tela não diz que desligou', async () => {
  openApp('/hoje', { 'GET /api/auth/me': loggedIn, 'PUT /api/settings/ai': failure })

  const turnOff = await screen.findByRole('button', { name: 'Desligar IA' })
  waitForButton()
  await userEvent.click(turnOff)

  expect(await screen.findByRole('alert')).toBeVisible()
  expect(screen.getByText('IA ligada.')).toBeVisible()
})

test('sem saber se a IA está ligada, avisa sem esconder a lista do dia', async () => {
  openApp('/hoje', { 'GET /api/auth/me': loggedIn, 'GET /api/settings/ai': failure })

  expect(await screen.findByRole('alert')).toBeVisible()
  expect(await screen.findByText('Nada atrasado e nada para hoje.')).toBeVisible()
})

test('"Tentar de novo" só consulta de novo, sem ligar nem desligar a IA', async () => {
  let isDown = true
  const { requests } = openApp('/hoje', {
    'GET /api/auth/me': loggedIn,
    'GET /api/settings/ai': () => (isDown ? failure() : Response.json({ isEnabled: true })),
  })
  const retry = await screen.findByRole('button', { name: 'Tentar de novo' })
  isDown = false
  waitForButton()

  await userEvent.click(retry)

  expect(await screen.findByText('IA ligada.')).toBeVisible()
  expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  expect(requests.filter((request) => request.method === 'PUT')).toHaveLength(0)
})

test('o segundo toque em "Tentar de novo" não desliga a IA', async () => {
  let isDown = true
  const { requests } = openApp('/hoje', {
    'GET /api/auth/me': loggedIn,
    'GET /api/settings/ai': () => (isDown ? failure() : Response.json({ isEnabled: true })),
    'PUT /api/settings/ai': () => Response.json({ isEnabled: false }),
  })
  const button = await screen.findByRole('button', { name: 'Tentar de novo' })
  isDown = false
  waitForButton()

  await userEvent.click(button)
  expect(await screen.findByText('IA ligada.')).toBeVisible()
  vi.advanceTimersByTime(799)
  await userEvent.click(button)

  expect(button).toHaveFocus()
  expect(button).toBeEnabled()
  expect(requests.filter((request) => request.method === 'PUT')).toHaveLength(0)

  // Passado o instante, o toque é de propósito.
  vi.advanceTimersByTime(1)
  await userEvent.click(button)

  expect(await screen.findByText('IA desligada.')).toBeVisible()
  expect(requests.filter((request) => request.method === 'PUT')).toHaveLength(1)
})

test('o segundo toque em "Ligar IA" não a desliga em seguida', async () => {
  const { requests } = openApp('/hoje', {
    'GET /api/auth/me': loggedIn,
    'GET /api/settings/ai': () => Response.json({ isEnabled: false }),
    'PUT /api/settings/ai': async (request) => Response.json(await request.clone().json()),
  })
  const button = await screen.findByRole('button', { name: 'Ligar IA' })
  waitForButton()

  await userEvent.click(button)
  expect(await screen.findByText('IA ligada.')).toBeVisible()
  await userEvent.click(button)

  expect(button).toHaveFocus()
  expect(screen.getByText('IA ligada.')).toBeVisible()
  expect(requests.filter((request) => request.method === 'PUT')).toHaveLength(1)
})

test('a IA já tem lugar antes de carregar, sem prender a lista nem poder ser desligada', async () => {
  let respond!: (response: Response) => void
  const { requests } = openApp('/hoje', {
    'GET /api/auth/me': loggedIn,
    'GET /api/settings/ai': () => new Promise<Response>((resolve) => (respond = resolve)),
  })
  expect(await screen.findByText('Nada atrasado e nada para hoje.')).toBeVisible()
  const section = screen.getByRole('region', { name: 'Assistente de IA' })
  const button = within(section).getByRole('button', { name: 'Aguarde…' })
  expect(button).toBeDisabled()
  expect(screen.queryByText(/IA (des)?ligada\./)).not.toBeInTheDocument()

  await userEvent.click(button)
  respond(Response.json({ isEnabled: true }))

  expect(await screen.findByText('IA ligada.')).toBeVisible()
  expect(screen.getByRole('region', { name: 'Assistente de IA' })).toBe(section)
  expect(within(section).getByRole('button', { name: 'Desligar IA' })).toBeEnabled()
  expect(requests.filter((request) => request.method === 'PUT')).toHaveLength(0)
})
