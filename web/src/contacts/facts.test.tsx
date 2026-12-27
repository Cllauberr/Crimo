import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import axe from 'axe-core'
import { expect, test } from 'vitest'
import { loggedIn, openApp } from '../test-app'
import type { Fact } from './contacts'
import type { Message } from './messages'

const contactId = '0197a1c0-0000-7000-8000-00000000000a'
const route = `/api/contacts/${contactId}`
const income: Fact = {
  id: 'renda',
  kind: 'DeclaredIncome',
  value: 'R$ 3.000',
  status: 'Declared',
  sourceMessageId: 'm1',
}
const region: Fact = { ...income, id: 'regiao', kind: 'Region', value: 'Crateús' }
const confirmed: Fact = { ...region, status: 'Confirmed', sourceMessageId: null }
const conflict: Fact = { ...region, id: 'outra', value: 'Sobral', status: 'Conflict' }
const old: Message = {
  id: 'm1',
  author: 'Contact',
  type: 'Text',
  body: 'tiro uns 3 mil',
  status: 'Received',
  sentAt: '2026-03-12T02:30:00+00:00',
}

async function openContact(start: Fact[], answers: Parameters<typeof openApp>[1] = {}) {
  const server = { facts: start }
  const app = openApp(`/clientes/${contactId}`, {
    'GET /api/auth/me': loggedIn,
    [`GET ${route}`]: () =>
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
        facts: server.facts,
        nextActions: [],
      }),
    ...answers,
  })
  const section = within(await screen.findByRole('region', { name: 'O que já sabemos' }))
  const sent = () =>
    Promise.all(
      app.requests
        .filter((request) => request.method === 'PATCH')
        .map(async (request) => [request.url.split('/').at(-1), await request.json()]),
    )
  return { ...app, server, section, sent }
}

const button = (name: string) => screen.getByRole('button', { name })

test('os fatos aparecem na ordem da qualificação, com a situação de cada um', async () => {
  const { section } = await openContact([income, confirmed])

  const [first, second] = section.getAllByRole('listitem')
  expect(first).toHaveTextContent(/^RegiãoCrateúsConfirmado por você/)
  expect(second).toHaveTextContent(/^RendaR\$ 3.000Dito pelo cliente/)
  expect(within(first!).queryByRole('button', { name: /Confirmar|Vale/ })).toBeNull()
  expect(within(first!).queryByRole('link')).toBeNull()
})

test('sem fatos, a ficha explica de onde eles vêm', async () => {
  const { section } = await openContact([])
  expect(section.getByText(/aparece aqui/)).toBeVisible()
})

test('confirmar é um toque só', async () => {
  const { server, sent } = await openContact([region], {
    [`PATCH ${route}/facts/${region.id}`]: () => {
      server.facts = [confirmed]
      return Response.json(confirmed)
    },
  })

  await userEvent.click(button('Confirmar: Região: Crateús'))

  expect(await screen.findByText('Confirmado por você')).toBeVisible()
  expect(await sent()).toEqual([[region.id, { value: 'Crateús' }]])
  expect(screen.getByRole('heading', { name: 'O que já sabemos' })).toHaveFocus()
})

test('na divergência, o corretor escolhe qual dos dois vale', async () => {
  const { server, sent } = await openContact([confirmed, conflict], {
    [`PATCH ${route}/facts/${confirmed.id}`]: () => {
      server.facts = [confirmed]
      return Response.json(confirmed)
    },
  })
  expect(screen.getByText(/Qual vale/)).toBeVisible()
  expect(button('Vale este: Região: Sobral')).toBeEnabled()

  await userEvent.click(button('Vale este: Região: Crateús'))

  await waitFor(() => expect(screen.queryByText('Sobral')).toBeNull())
  expect(await sent()).toEqual([[confirmed.id, { value: 'Crateús' }]])
})

test('corrigir abre com o valor atual e salva o novo', async () => {
  const { server, sent } = await openContact([region], {
    [`PATCH ${route}/facts/${region.id}`]: () => {
      server.facts = [{ ...confirmed, id: 'nova', value: 'Novo Oriente' }]
      return Response.json(server.facts[0])
    },
  })

  await userEvent.click(button('Corrigir: Região: Crateús'))
  expect(screen.getByLabelText('Valor certo')).toHaveFocus()
  await userEvent.clear(screen.getByLabelText('Valor certo'))
  await userEvent.type(screen.getByLabelText('Valor certo'), 'Novo Oriente')
  await userEvent.click(button('Salvar'))

  expect(await screen.findByText('Novo Oriente')).toBeVisible()
  expect(screen.queryByLabelText('Valor certo')).toBeNull()
  expect(await sent()).toEqual([[region.id, { value: 'Novo Oriente' }]])
})

test('fato trocado durante a correção não apaga o que o corretor digitou', async () => {
  const replaced: Fact = { ...region, id: 'nova', value: 'Sobral' }
  const { server, queryClient, sent } = await openContact([region], {
    [`PATCH ${route}/facts/${replaced.id}`]: () => {
      server.facts = [{ ...confirmed, value: 'Novo Oriente' }]
      return Response.json(server.facts[0])
    },
  })
  await userEvent.click(button('Corrigir: Região: Crateús'))
  await userEvent.clear(screen.getByLabelText('Valor certo'))
  await userEvent.type(screen.getByLabelText('Valor certo'), 'Novo Oriente')

  server.facts = [replaced]
  await queryClient.invalidateQueries({ queryKey: ['contacts', 'detail'] })
  expect(await screen.findByText(/disse outra coisa enquanto/)).toBeVisible()
  expect(screen.getByLabelText('Valor certo')).toHaveValue('Novo Oriente')
  await userEvent.click(button('Salvar'))

  await waitFor(() => expect(screen.queryByText('Sobral')).toBeNull())
  expect(await sent()).toEqual([['nova', { value: 'Novo Oriente' }]])
})

test('fato que outro aparelho já trocou mostra o aviso e o valor atual', async () => {
  const { server } = await openContact([region], {
    [`PATCH ${route}/facts/${region.id}`]: () => {
      server.facts = [{ ...confirmed, id: 'nova', value: 'Sobral' }]
      return Response.json({ title: 'Este dado já foi trocado.', status: 409 }, { status: 409 })
    },
  })

  await userEvent.click(button('Confirmar: Região: Crateús'))

  expect(await screen.findByRole('alert')).toHaveTextContent('já foi trocado')
  expect(screen.getByText('Sobral')).toBeVisible()
})

test('ver a mensagem busca as anteriores até achar a de origem', async () => {
  const newest: Message = { ...old, id: 'm3', body: 'blz' }
  const middle: Message = { ...old, id: 'm2', body: 'ok' }
  const pages: Record<string, object> = {
    início: { items: [newest], nextCursor: 'm3' },
    m3: { items: [middle], nextCursor: 'm2' },
    m2: { items: [old], nextCursor: null },
  }
  await openContact([income], {
    [`GET ${route}/messages`]: (request) =>
      Response.json(pages[new URL(request.url).searchParams.get('cursor') ?? 'início']),
  })

  await userEvent.click(screen.getByRole('link', { name: 'Ver mensagem: Renda: R$ 3.000' }))

  const text = await screen.findByText('tiro uns 3 mil')
  await waitFor(() => expect(text.closest('li')).toHaveFocus())
})

test('se as mensagens anteriores não chegam, a busca para e avisa', async () => {
  const { requests } = await openContact([income], {
    [`GET ${route}/messages`]: (request) =>
      new URL(request.url).searchParams.has('cursor')
        ? Response.json({ title: 'Erro', status: 500 }, { status: 500 })
        : Response.json({ items: [{ ...old, id: 'm3' }], nextCursor: 'm3' }),
  })
  await userEvent.click(screen.getByRole('link', { name: /Ver mensagem/ }))
  expect(await screen.findByRole('alert')).toBeVisible()
  await new Promise((resolve) => setTimeout(resolve, 100))
  expect(requests.filter((request) => request.url.includes('cursor='))).toHaveLength(1)
})

test('os fatos passam na verificação automática de acessibilidade', async () => {
  await openContact([confirmed, conflict, income])
  await userEvent.click(button('Corrigir: Renda: R$ 3.000'))
  const result = await axe.run(screen.getByRole('region', { name: 'O que já sabemos' }), {
    rules: { 'color-contrast': { enabled: false } },
  })
  expect(result.violations.map((violation) => violation.id)).toEqual([])
})
