import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import axe from 'axe-core'
import { expect, test } from 'vitest'
import { loggedIn, loggedOut, openApp, session } from '../test-app'
import { formatDuration } from './formatDuration'
import type { PilotReport } from './pilotReport'

const report: PilotReport = {
  reactivatedContacts: 1234,
  visitsFromReactivation: 5,
  proposalsFromReactivation: 1,
  activeDays: 12,
  medianFirstResponseSeconds: 90.4,
}
const nothing: PilotReport = {
  reactivatedContacts: 0,
  visitsFromReactivation: 0,
  proposalsFromReactivation: 0,
  activeDays: 0,
  medianFirstResponseSeconds: null,
}
const page = '/hoje/indicadores'
const route = 'GET /api/reports/pilot'
const user = { 'GET /api/auth/me': loggedIn }

/** O nome de cada indicador com o número que vem logo depois dele. */
async function readIndicators() {
  const names = await screen.findAllByRole('term')
  return names.map((name) => [name.textContent, name.nextElementSibling?.textContent])
}

test('a tela de hoje leva aos cinco números, cada um ligado ao seu nome', async () => {
  openApp('/hoje', { ...user, [route]: () => Response.json(report) })

  await userEvent.click(await screen.findByRole('link', { name: 'Ver indicadores' }))

  expect(await readIndicators()).toEqual([
    ['Clientes que voltaram a conversar', '1.234 clientes'],
    ['Clientes que foram para a etapa Visita', '5 clientes'],
    ['Clientes que foram para a etapa Negociação', '1 cliente'],
    ['Dias de uso', '12 dias'],
    ['Tempo até a primeira resposta', '1 minuto e 30 segundos'],
  ])
  expect(screen.getByText(/Conta clientes, e não cada visita feita/)).toBeVisible()
  expect(screen.getByText(/não diz quantas propostas foram feitas/)).toBeVisible()
  expect((await axe.run(document.querySelector('main')!)).violations).toEqual([])
})

test('sem nada ainda, zero e falta de dados aparecem diferentes', async () => {
  openApp(page, { ...user, [route]: () => Response.json(nothing) })

  expect((await readIndicators()).map(([, value]) => value)).toEqual([
    'Nenhum cliente',
    'Nenhum cliente',
    'Nenhum cliente',
    'Nenhum dia',
    'Ainda sem dados',
  ])
})

test('um só fica no singular', async () => {
  openApp(page, {
    ...user,
    [route]: () => Response.json({ ...report, reactivatedContacts: 1, activeDays: 1 }),
  })

  const values = (await readIndicators()).map(([, value]) => value)

  expect(values[0]).toBe('1 cliente')
  expect(values[3]).toBe('1 dia')
})

test.each([
  [0, 'Menos de 1 segundo'],
  [0.99, 'Menos de 1 segundo'],
  [1, '1 segundo'],
  [59.4, '59 segundos'],
  [59.6, '1 minuto'],
  [61, '1 minuto e 1 segundo'],
  [3599.6, '1 hora'],
  [3661, '1 hora e 1 minuto'],
  [7200, '2 horas'],
  [86_399, '1 dia'],
  [2 * 86_400 + 3 * 3600 + 59, '2 dias e 3 horas'],
  [45 * 86_400, '45 dias'],
])('%d segundos aparecem como "%s"', (seconds, text) => {
  expect(formatDuration(seconds)).toBe(text)
})

test('abrir de novo espera os números atuais, sem mostrar os antigos', async () => {
  let answer: () => Response | Promise<Response> = () => Response.json(nothing)
  openApp(page, { ...user, [route]: () => answer() })
  await screen.findByText('Ainda sem dados')
  await userEvent.click(screen.getByRole('link', { name: 'Voltar para hoje' }))
  let respond = (response: Response): void => void response
  answer = () => new Promise((resolve) => (respond = resolve))

  await userEvent.click(await screen.findByRole('link', { name: 'Ver indicadores' }))

  expect(await screen.findByText('Carregando…')).toHaveAttribute('role', 'status')
  expect(screen.queryByRole('term')).not.toBeInTheDocument()
  respond(Response.json(report))
  expect(await screen.findByText('12 dias')).toBeVisible()
  expect(screen.queryByText('Carregando…')).not.toBeInTheDocument()
})

test.each([
  [
    'sem internet',
    'Sem conexão',
    () => {
      throw new TypeError('Failed to fetch')
    },
  ],
  [
    'com erro da API',
    'Algo deu errado.',
    () => Response.json({ title: 'Algo deu errado.', status: 500 }, { status: 500 }),
  ],
])('%s, avisa e deixa tentar de novo', async (_, message, fail) => {
  let isBroken = true
  openApp(page, { ...user, [route]: () => (isBroken ? fail() : Response.json(report)) })
  expect(await screen.findByRole('alert')).toHaveTextContent(message)
  expect(screen.queryByRole('term')).not.toBeInTheDocument()
  expect(screen.queryByText(/última vez/)).not.toBeInTheDocument()
  isBroken = false

  await userEvent.click(screen.getByRole('button', { name: 'Tentar de novo' }))

  expect(await screen.findByText('12 dias')).toBeVisible()
  expect(screen.queryByRole('alert')).not.toBeInTheDocument()
})

test('se a atualização falha, diz que os números são da última vez', async () => {
  let isOffline = false
  const { queryClient } = openApp(page, {
    ...user,
    [route]: () => {
      if (isOffline) throw new TypeError('Failed to fetch')
      return Response.json(report)
    },
  })
  await screen.findByText('12 dias')
  expect(screen.queryByText(/última vez/)).not.toBeInTheDocument()
  isOffline = true

  void queryClient.refetchQueries({ queryKey: ['pilot-report'] })

  const alert = await screen.findByRole('alert')
  expect(alert).toHaveTextContent('Sem conexão')
  expect(alert).toHaveTextContent('Os números abaixo são da última vez que carregaram.')
  expect(screen.getByText('12 dias')).toBeVisible()
  isOffline = false

  await userEvent.click(screen.getByRole('button', { name: 'Tentar de novo' }))

  await waitFor(() => expect(screen.queryByText(/última vez/)).not.toBeInTheDocument())
  expect(screen.getByText('12 dias')).toBeVisible()
})

test('sessão expirada volta para a entrada', async () => {
  openApp(page, { ...user, [route]: loggedOut })

  expect(await screen.findByLabelText('E-mail')).toBeInTheDocument()
})

test('os números de uma conta não aparecem para quem entra depois', async () => {
  let answer: () => Response | Promise<Response> = () => Response.json(report)
  const { queryClient } = openApp(page, {
    ...user,
    [route]: () => answer(),
    'POST /api/auth/logout': () => new Response(null, { status: 204 }),
    'POST /api/auth/login': () => Response.json({ ...session, brokerId: 'outro-corretor' }),
  })
  await screen.findByText('12 dias')
  await userEvent.click(screen.getByRole('link', { name: 'Hoje' }))
  await userEvent.click(await screen.findByRole('button', { name: 'Sair' }))
  await userEvent.type(await screen.findByLabelText('E-mail'), 'outro@exemplo.test')
  await waitFor(() =>
    expect(
      JSON.stringify(
        queryClient
          .getQueryCache()
          .getAll()
          .map((q) => q.state.data),
      ),
    ).not.toContain('1234'),
  )
  answer = () => new Promise(() => {})
  await userEvent.type(screen.getByLabelText('Senha'), 'senha ficticia 123')
  await userEvent.click(screen.getByRole('button', { name: 'Entrar' }))

  await userEvent.click(await screen.findByRole('link', { name: 'Ver indicadores' }))

  expect(await screen.findByText('Carregando…')).toBeInTheDocument()
  expect(screen.queryByText('12 dias')).not.toBeInTheDocument()
})
