import { act, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import axe from 'axe-core'
import { expect, test } from 'vitest'
import { loggedIn, openApp } from '../test-app'
import type { Conversation, Message } from './messages'

const contactId = '0197a1c0-0000-7000-8000-00000000000a'
const route = `/api/contacts/${contactId}`
const open = '2099-03-12T02:30:00+00:00'
const aiInControl: Conversation = { control: 'Ai', windowClosesAt: open, openHandoff: null }
const brokerInControl: Conversation = { ...aiInControl, control: 'Broker' }
const waiting: Conversation = {
  control: 'WaitingBroker',
  windowClosesAt: open,
  openHandoff: {
    id: 'h1',
    reason: 'Negotiation',
    summary: 'Pediu desconto',
    openedAt: '2027-03-12T02:30:00+00:00',
  },
}
const contact = {
  id: contactId,
  name: 'Maria Exemplo',
  phone: null,
  source: 'WhatsApp',
  stage: 'New',
  lostReason: null,
  consent: 'Unknown',
  lastMessageAt: null,
}
const sent: Message = {
  id: 'm1',
  author: 'Broker',
  type: 'Text',
  body: 'Oi!\nTudo bem?',
  status: 'Queued',
  sentAt: '2027-03-12T02:30:00+00:00',
}

/** A API de mentira guarda o que mudou, como a de verdade. */
async function openContact(
  start: Conversation,
  answers: Parameters<typeof openApp>[1] = {},
  hash = '',
) {
  const server = { conversation: start, messages: [] as Message[] }
  const app = openApp(`/clientes/${contactId}${hash}`, {
    'GET /api/auth/me': loggedIn,
    [`GET ${route}`]: () =>
      Response.json({ contact, conversation: server.conversation, facts: [], nextActions: [] }),
    [`GET ${route}/messages`]: () => Response.json({ items: server.messages, nextCursor: null }),
    [`POST ${route}/messages`]: () => {
      server.messages = [sent]
      server.conversation = brokerInControl
      return Response.json(sent, { status: 202 })
    },
    [`PUT ${route}/control`]: async (request) => {
      const { control } = (await request.json()) as { control: 'Ai' | 'Broker' }
      server.conversation = { ...aiInControl, control }
      return Response.json(server.conversation)
    },
    ...answers,
  })
  await screen.findByRole('heading', { name: 'Conversa' })
  return { ...app, server }
}

const button = (name: string) => screen.getByRole('button', { name })
const field = () => screen.getByLabelText('Sua mensagem')
const bodyOf = (requests: Request[], method: string) =>
  requests.find((request) => request.method === method)!.json()

test('responder envia o texto, assume a conversa e limpa o campo', async () => {
  const { requests } = await openContact(aiInControl)
  expect(screen.getByText('A IA responde este cliente.')).toBeVisible()
  expect(field()).toHaveAccessibleDescription('Ao enviar, você assume a conversa.')

  await userEvent.type(field(), 'Oi!{Enter}Tudo bem?')
  await userEvent.click(button('Enviar'))

  expect(await screen.findByText(/Você responde este cliente/)).toBeVisible()
  expect(await bodyOf(requests, 'POST')).toEqual({ body: 'Oi!\nTudo bem?' })
  expect(await screen.findByText(/Enviando/, { selector: 'span' })).toBeVisible()
  await waitFor(() => expect(field()).toHaveValue(''))
  expect(field()).toHaveFocus()
  expect(field()).not.toHaveAccessibleDescription()
})

test('dois toques no mesmo instante enviam uma vez só, e dá para enviar outra depois', async () => {
  const { requests } = await openContact(brokerInControl)
  const posts = () => requests.filter((request) => request.method === 'POST')
  await userEvent.type(field(), 'Oi!')

  act(() => {
    button('Enviar').click()
    button('Enviar').click()
  })
  await waitFor(() => expect(field()).toHaveValue(''))
  expect(posts()).toHaveLength(1)

  await waitFor(() => expect(button('Enviar')).toBeEnabled())
  await userEvent.type(field(), 'Outra')
  await userEvent.click(button('Enviar'))
  await waitFor(() => expect(posts()).toHaveLength(2))
})

test('envio recusado mantém o texto e explica o motivo', async () => {
  await openContact(brokerInControl, {
    [`POST ${route}/messages`]: () =>
      Response.json(
        { title: 'Passaram 24 horas da última mensagem do cliente.', status: 409 },
        { status: 409 },
      ),
  })

  await userEvent.type(field(), 'Oi!')
  await userEvent.click(button('Enviar'))

  expect(await screen.findByRole('alert')).toHaveTextContent('Passaram 24 horas')
  expect(field()).toHaveValue('Oi!')
})

test('se a resposta do envio se perde, a conversa mostra que a mensagem saiu', async () => {
  const { server } = await openContact(brokerInControl, {
    [`POST ${route}/messages`]: () => {
      server.messages = [sent]
      throw new TypeError('Failed to fetch')
    },
  })

  await userEvent.type(field(), 'Oi!')
  await userEvent.click(button('Enviar'))

  expect(await screen.findByRole('alert')).toHaveTextContent('Sem conexão')
  expect(await screen.findByText(/Tudo bem/)).toBeVisible()
})

test('conversa que espera o corretor mostra o motivo e pode ser assumida e devolvida', async () => {
  const { requests } = await openContact(waiting)
  expect(screen.getByText('Pediu desconto')).toBeVisible()

  await userEvent.click(button('Assumir conversa'))
  expect(await screen.findByText(/Você responde este cliente/)).toBeVisible()
  expect(await bodyOf(requests, 'PUT')).toEqual({ control: 'Broker' })
  expect(screen.queryByText('Pediu desconto')).toBeNull()
  await waitFor(() => expect(screen.getByRole('heading', { name: 'Conversa' })).toHaveFocus())
  expect(screen.queryByRole('button', { name: 'Assumir conversa' })).toBeNull()

  await userEvent.click(button('Devolver à IA'))
  expect(await screen.findByText('A IA responde este cliente.')).toBeVisible()
  expect(screen.queryByRole('button', { name: 'Devolver à IA' })).toBeNull()
})

test('depois de 24 horas não dá para escrever, mas dá para assumir', async () => {
  await openContact({ ...waiting, windowClosesAt: '2020-03-12T02:30:00+00:00' })

  expect(screen.getByText(/Passaram 24 horas/)).toBeVisible()
  expect(screen.queryByLabelText('Sua mensagem')).toBeNull()
  expect(button('Assumir conversa')).toBeEnabled()
})

test('quem nunca escreveu não tem conversa para assumir', async () => {
  await openContact({ ...aiInControl, windowClosesAt: null })

  expect(await screen.findByText('Nenhuma mensagem ainda.')).toBeVisible()
  expect(screen.queryByLabelText('Sua mensagem')).toBeNull()
  expect(screen.queryByRole('button', { name: 'Assumir conversa' })).toBeNull()
})

test('com a IA desligada, a ficha não diz que ela responde', async () => {
  await openContact(aiInControl, {
    'GET /api/settings/ai': () => Response.json({ isEnabled: false }),
  })

  expect(await screen.findByText(/A IA está desligada/)).toBeVisible()
  expect(screen.queryByText('A IA responde este cliente.')).toBeNull()
})

test('vindo de Hoje, a ficha abre na conversa', async () => {
  await openContact(waiting, {}, '#conversa')
  await waitFor(() => expect(screen.getByRole('heading', { name: 'Conversa' })).toHaveFocus())
})

test('responder e assumir passam na verificação automática de acessibilidade', async () => {
  await openContact(waiting)
  const section = screen.getByRole('region', { name: 'Conversa' })
  const result = await axe.run(section, { rules: { 'color-contrast': { enabled: false } } })
  expect(result.violations.map((violation) => violation.id)).toEqual([])
})
