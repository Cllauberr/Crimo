import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import axe from 'axe-core'
import { expect, test } from 'vitest'
import { loggedIn, openApp } from '../test-app'
import type { Message } from './messages'

const contactId = '0197a1c0-0000-7000-8000-00000000000a'
const question: Message = {
  id: 'm1',
  author: 'Contact',
  type: 'Text',
  body: 'Oi, tem casa?\nNo centro',
  status: 'Received',
  sentAt: '2027-03-12T02:30:00+00:00',
}
const answer: Message = {
  ...question,
  id: 'm2',
  author: 'Ai',
  body: 'Tem sim!',
  status: 'Delivered',
  sentAt: '2027-03-12T02:31:00+00:00',
}

async function openConversation(answerMessages: (cursor: string | null) => Response) {
  const app = openApp(`/clientes/${contactId}`, {
    'GET /api/auth/me': loggedIn,
    [`GET /api/contacts/${contactId}`]: () =>
      Response.json({
        contact: {
          id: contactId,
          name: 'Maria Exemplo',
          phone: null,
          source: 'WhatsApp',
          stage: 'New',
          lostReason: null,
          consent: 'Unknown',
          lastMessageAt: null,
        },
        conversation: { control: 'Ai', windowClosesAt: null, openHandoff: null },
        facts: [],
        nextActions: [],
      }),
    [`GET /api/contacts/${contactId}/messages`]: (request) =>
      answerMessages(new URL(request.url).searchParams.get('cursor')),
  })
  await screen.findByRole('heading', { name: 'Conversa' })
  return app
}

const page = (items: Message[], nextCursor: string | null = null) =>
  Response.json({ items, nextCursor })
const findBox = () => screen.findByRole('group', { name: 'Mensagens' })
const itemsOf = (box: HTMLElement) => within(box).getAllByRole('listitem')

test('a conversa aparece na ordem de leitura, com autor, hora de Fortaleza e entrega', async () => {
  await openConversation(() => page([answer, question]))

  const [first, second] = itemsOf(await findBox())
  expect(first).toHaveTextContent(/^Cliente.*11\/03\/2027, 23:30$/)
  expect(within(first!).getByText(/tem casa/).textContent).toBe(question.body)
  expect(second).toHaveTextContent(/^IATem sim!.*23:31 · Entregue$/)
})

test('mídia mostra o tipo e a legenda, e envio com falha fica claro', async () => {
  await openConversation(() =>
    page([
      { ...answer, id: 'm5', author: 'Broker', status: 'Failed' },
      { ...question, id: 'm4', type: 'Unsupported', body: null },
      { ...question, id: 'm3', type: 'Image', body: 'A fachada' },
      { ...question, type: 'Audio', body: null },
    ]),
  )

  const [audio, image, unsupported, failed] = itemsOf(await findBox())
  expect(audio).toHaveTextContent('Áudio')
  expect(image).toHaveTextContent('ImagemA fachada')
  expect(unsupported).toHaveTextContent('Mensagem de um tipo que o sistema não mostra')
  expect(failed).toHaveTextContent(/^Você.*Não enviada$/)
})

test('as mensagens anteriores entram acima, e o foco não se perde', async () => {
  await openConversation((cursor) =>
    cursor === 'm2' ? page([question]) : page([answer], answer.id),
  )
  const box = await findBox()

  await userEvent.click(screen.getByRole('button', { name: 'Mostrar anteriores' }))

  await waitFor(() => expect(itemsOf(box)).toHaveLength(2))
  expect(itemsOf(box)[0]).toHaveTextContent('Oi, tem casa?')
  expect(screen.queryByRole('button', { name: 'Mostrar anteriores' })).toBeNull()
  await waitFor(() => expect(box).toHaveFocus())
})

test('cliente sem mensagens recebe um aviso', async () => {
  await openConversation(() => page([]))
  expect(await screen.findByText('Nenhuma mensagem ainda.')).toBeVisible()
})

test('falha na conversa não esconde a ficha e permite tentar de novo', async () => {
  let fails = true
  await openConversation(() =>
    fails ? Response.json({ title: 'Erro', status: 500 }, { status: 500 }) : page([question]),
  )
  expect(await screen.findByRole('alert')).toBeVisible()
  expect(screen.getByRole('heading', { name: 'Próximas ações' })).toBeVisible()

  fails = false
  await userEvent.click(screen.getByRole('button', { name: 'Tentar de novo' }))
  expect(await screen.findByText(/tem casa/)).toBeVisible()
})

test('a conversa passa na verificação automática de acessibilidade', async () => {
  await openConversation(() => page([answer, question], question.id))
  const result = await axe.run(await findBox(), { rules: { 'color-contrast': { enabled: false } } })
  expect(result.violations.map((violation) => violation.id)).toEqual([])
})
