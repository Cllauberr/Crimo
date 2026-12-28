import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, test } from 'vitest'
import { loggedIn, openApp } from '../test-app'

const failure = () => Response.json({ title: 'Erro', status: 500 }, { status: 500 })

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

  await userEvent.click(screen.getByRole('button', { name: 'Desligar IA' }))

  expect(await screen.findByText('IA desligada.')).toBeVisible()
  expect(await requests.find((request) => request.method === 'PUT')!.json()).toEqual({
    isEnabled: false,
  })
  const turnOn = screen.getByRole('button', { name: 'Ligar IA' })
  expect(turnOn).toHaveFocus()
  await userEvent.click(turnOn)
  expect(await screen.findByText('IA ligada.')).toBeVisible()
})

test('se não der para desligar, a tela não diz que desligou', async () => {
  openApp('/hoje', { 'GET /api/auth/me': loggedIn, 'PUT /api/settings/ai': failure })

  await userEvent.click(await screen.findByRole('button', { name: 'Desligar IA' }))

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

  await userEvent.click(retry)

  expect(await screen.findByText('IA ligada.')).toBeVisible()
  expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  expect(requests.filter((request) => request.method === 'PUT')).toHaveLength(0)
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
