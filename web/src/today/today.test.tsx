import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, test } from 'vitest'
import type { Contact, NextAction } from '../contacts/contacts'
import { loggedIn, openApp } from '../test-app'
import type { Day } from './day'

const maria: Contact = {
  id: '0197a1c0-0000-7000-8000-00000000000a',
  name: 'Maria Exemplo',
  phone: '+5588999990001',
  source: 'Indicação',
  stage: 'New',
  lostReason: null,
  consent: 'Unknown',
  lastMessageAt: null,
}
const semNome: Contact = { ...maria, id: 'sem-nome', name: null, phone: '+5588999990002' }
const late: NextAction = {
  id: 'atrasada',
  contactId: maria.id,
  type: 'BrokerTask',
  dueAt: '2027-03-10T12:00:00Z',
  note: 'Ligar',
  status: 'Pending',
}
// 23h30 do dia 11 em Fortaleza, embora em UTC já seja dia 12.
const night: NextAction = {
  ...late,
  id: 'de-noite',
  contactId: semNome.id,
  type: 'FollowUp',
  dueAt: '2027-03-12T02:30:00Z',
  note: null,
}
const emptyDay: Day = { date: '2027-03-11', handoffs: [], actions: [] }
const busyDay: Day = {
  ...emptyDay,
  actions: [
    { contact: maria, action: late, isOverdue: true },
    { contact: semNome, action: night, isOverdue: false },
  ],
}
const session = { 'GET /api/auth/me': loggedIn }
const sectionOf = async (title: string) =>
  within((await screen.findByRole('heading', { name: title })).closest('section')!)

test('mostra a data, as atrasadas e as de hoje no horário de Fortaleza', async () => {
  openApp('/hoje', { ...session, 'GET /api/day': () => Response.json(busyDay) })

  const overdue = (await sectionOf('Atrasadas (1)')).getByRole('link')
  expect(overdue).toHaveTextContent('Maria Exemplo')
  expect(overdue).toHaveTextContent('Tarefa: Ligar')
  expect(overdue).toHaveTextContent('10/03/2027, 09:00')
  const today = (await sectionOf('Para hoje (1)')).getByRole('link')
  expect(today).toHaveTextContent('(88) 99999-0002')
  expect(today).toHaveTextContent('Retomar conversa')
  expect(today).toHaveTextContent('23:30')
  expect(screen.getByText('quinta-feira, 11 de março')).toBeInTheDocument()
  expect(screen.queryByText(/transferidas/)).not.toBeInTheDocument()
})

test('cliente sem nome e sem telefone aparece como "Sem nome"', async () => {
  const contact = { ...semNome, phone: null }
  const day: Day = { ...emptyDay, actions: [{ contact, action: night, isOverdue: false }] }
  openApp('/hoje', { ...session, 'GET /api/day': () => Response.json(day) })

  expect((await sectionOf('Para hoje (1)')).getByRole('link')).toHaveTextContent('Sem nome')
})

test('as conversas transferidas ficam no topo', async () => {
  const handoff = {
    id: 'transferencia',
    reason: 'RequestedHuman' as const,
    summary: 'Pediu para falar com o corretor',
    openedAt: '2027-03-11T13:00:00Z',
  }
  const day: Day = { ...busyDay, handoffs: [{ contact: maria, handoff }] }
  openApp('/hoje', { ...session, 'GET /api/day': () => Response.json(day) })

  const section = await sectionOf('Conversas transferidas (1)')

  expect(section.getByRole('link')).toHaveTextContent('Pediu para falar com o corretor')
  expect(screen.getAllByRole('heading', { level: 2 }).map((title) => title.textContent)).toEqual([
    'Conversas transferidas (1)',
    'Atrasadas (1)',
    'Para hoje (1)',
  ])
})

test('o link dos indicadores fica acima do que ainda vai chegar', async () => {
  let respond!: (response: Response) => void
  openApp('/hoje', {
    ...session,
    'GET /api/day': () => new Promise<Response>((resolve) => (respond = resolve)),
  })
  const link = await screen.findByRole('link', { name: 'Ver indicadores' })
  const isAbove = (other: HTMLElement) =>
    Boolean(link.compareDocumentPosition(other) & Node.DOCUMENT_POSITION_FOLLOWING)
  expect(isAbove(screen.getByText('Carregando…'))).toBe(true)

  respond(Response.json(busyDay))

  expect(isAbove(await screen.findByRole('link', { name: /Maria/ }))).toBe(true)
  expect(isAbove(await screen.findByRole('region', { name: 'Assistente de IA' }))).toBe(true)
  expect(screen.getByRole('link', { name: 'Ver indicadores' })).toBe(link)
})

test('sem nada para fazer, a tela diz isso', async () => {
  openApp('/hoje', { ...session, 'GET /api/day': () => Response.json(emptyDay) })

  expect(await screen.findByText('Nada atrasado e nada para hoje.')).toBeInTheDocument()
})

test('sem internet, avisa e deixa tentar de novo', async () => {
  let isOffline = true
  openApp('/hoje', {
    ...session,
    'GET /api/day': () => {
      if (isOffline) throw new TypeError('Failed to fetch')
      return Response.json(busyDay)
    },
  })
  expect(await screen.findByRole('alert')).toHaveTextContent('Sem conexão')
  isOffline = false

  await userEvent.click(screen.getByRole('button', { name: 'Tentar de novo' }))

  expect(await screen.findByRole('link', { name: /Maria/ })).toBeInTheDocument()
  expect(screen.queryByRole('alert')).not.toBeInTheDocument()
})

test('ação concluída na ficha não reaparece ao voltar, nem com a rede lenta', async () => {
  const other = { ...late, id: 'outra', note: 'Visitar', dueAt: '2099-03-11T12:00:00Z' }
  let answerDay: () => Response | Promise<Response> = () => Response.json(busyDay)
  let actions: NextAction[] = [late, other]
  openApp('/hoje', {
    ...session,
    'GET /api/day': () => answerDay(),
    [`GET /api/contacts/${maria.id}`]: () =>
      Response.json({
        contact: maria,
        conversation: { control: 'Ai', windowClosesAt: null, openHandoff: null },
        facts: [],
        nextActions: actions,
      }),
    [`PATCH /api/next-actions/${late.id}`]: () => {
      actions = [other, { ...late, status: 'Done' }]
      return Response.json(actions[1])
    },
  })
  await userEvent.click(await screen.findByRole('link', { name: /Maria/ }))
  await userEvent.click((await screen.findAllByRole('button', { name: 'Concluir' }))[0]!)
  await screen.findByText('Encerradas (1)')
  let respond = (response: Response): void => void response
  answerDay = () => new Promise((resolve) => (respond = resolve))

  await userEvent.click(screen.getByRole('button', { name: 'Voltar do navegador' }))

  expect(await screen.findByText('Carregando…')).toBeInTheDocument()
  expect(screen.queryByRole('link', { name: /Maria/ })).not.toBeInTheDocument()
  respond(Response.json(emptyDay))
  expect(await screen.findByText('Nada atrasado e nada para hoje.')).toBeInTheDocument()
})

test.each(['/hoje', `/clientes/${maria.id}`])(
  'voltar antes de a conclusão terminar mostra a lista certa (começando em %s)',
  async (start) => {
    const other = { ...late, id: 'outra', note: 'Visitar', dueAt: '2099-03-11T12:00:00Z' }
    let day = busyDay
    let finish = () => {}
    openApp(start, {
      ...session,
      'GET /api/day': () => Response.json(day),
      [`GET /api/contacts/${maria.id}`]: () =>
        Response.json({
          contact: maria,
          conversation: { control: 'Ai', windowClosesAt: null, openHandoff: null },
          facts: [],
          nextActions: [late, other],
        }),
      [`PATCH /api/next-actions/${late.id}`]: () =>
        new Promise((resolve) => {
          finish = () => {
            day = emptyDay
            resolve(Response.json({ ...late, status: 'Done' }))
          }
        }),
    })
    if (start === '/hoje') await userEvent.click(await screen.findByRole('link', { name: /Maria/ }))
    await userEvent.click((await screen.findAllByRole('button', { name: 'Concluir' }))[0]!)
    await userEvent.click(screen.getByRole('link', { name: 'Hoje' }))
    expect(await screen.findByRole('link', { name: /Maria/ })).toBeInTheDocument()

    finish()

    expect(await screen.findByText('Nada atrasado e nada para hoje.')).toBeInTheDocument()
  },
)
