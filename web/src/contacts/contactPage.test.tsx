import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import axe from 'axe-core'
import { expect, test } from 'vitest'
import { loggedIn, openApp } from '../test-app'
import { toInputs } from '../ui/dates'
import type { Contact, NextAction } from './contacts'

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
const call: NextAction = {
  id: '0197a1c0-0000-7000-8000-0000000000a1',
  contactId: maria.id,
  type: 'BrokerTask',
  dueAt: '2099-03-11T12:00:00+00:00',
  note: 'Ligar',
  status: 'Pending',
}
const visit: NextAction = {
  ...call,
  id: '0197a1c0-0000-7000-8000-0000000000a2',
  type: 'FollowUp',
  dueAt: '2020-03-12T02:30:00+00:00',
  note: null,
}

/** Uma API de mentira que guarda o que recebe, para a tela mostrar o resultado de verdade. */
async function openContact(contact: Contact, actions: NextAction[]) {
  const state = { contact, actions }
  const patch = async (request: Request) => {
    const id = request.url.split('/').at(-1)
    const body = await request.json()
    state.actions = state.actions.map((item) => (item.id === id ? { ...item, ...body } : item))
    return Response.json(state.actions.find((item) => item.id === id))
  }
  const app = openApp(`/clientes/${contact.id}`, {
    'GET /api/auth/me': loggedIn,
    [`GET /api/contacts/${contact.id}`]: () =>
      Response.json({
        contact: state.contact,
        conversation: { control: 'Ai', windowClosesAt: null, openHandoff: null },
        facts: [],
        nextActions: state.actions,
      }),
    [`PUT /api/contacts/${contact.id}/stage`]: async (request) => {
      state.contact = { ...state.contact, lostReason: null, ...(await request.json()) }
      return Response.json(state.contact)
    },
    [`POST /api/contacts/${contact.id}/next-actions`]: async (request) => {
      const created = { ...call, id: 'nova', note: null, ...(await request.json()) }
      state.actions = [...state.actions, created]
      return Response.json(created, { status: 201 })
    },
    [`PATCH /api/next-actions/${call.id}`]: patch,
    [`PATCH /api/next-actions/${visit.id}`]: patch,
  })
  await screen.findByRole('heading', { name: 'Maria Exemplo' })
  const bodiesOf = (method: string) =>
    Promise.all(app.requests.filter((item) => item.method === method).map((item) => item.json()))
  return { ...app, bodiesOf }
}

const itemOf = (text: RegExp) =>
  screen.getAllByRole('listitem').find((item) => text.test(item.textContent))!

test('a ficha mostra contato, etapa e ações no fuso de Fortaleza', async () => {
  await openContact(maria, [visit, call])

  expect(screen.getByRole('link', { name: '(88) 99999-0001' })).toHaveAttribute(
    'href',
    'tel:+5588999990001',
  )
  expect(screen.getByRole('combobox', { name: 'Etapa do cliente' })).toHaveDisplayValue('Novo')
  expect(itemOf(/Ligar/)).toHaveTextContent(/11\/03\/2099, 09:00/)
  expect(itemOf(/Ligar/)).not.toHaveTextContent('Atrasada')
  // 02:30 em UTC ainda é a noite anterior em Fortaleza.
  expect(itemOf(/Retomar conversa/)).toHaveTextContent(/11\/03\/2020, 23:30 · Atrasada/)
})

test('a ficha passa na verificação automática de acessibilidade', async () => {
  await openContact(maria, [visit, { ...call, status: 'Done' }])
  await userEvent.selectOptions(screen.getByRole('combobox'), 'Perdido')
  await userEvent.click(screen.getByRole('button', { name: 'Nova ação' }))

  // Contraste precisa de um navegador; título e idioma ficam no index.html, que não é carregado aqui.
  const notHere = ['color-contrast', 'document-title', 'html-has-lang']
  const result = await axe.run(
    { exclude: ['[data-browser-bar]'] },
    { rules: Object.fromEntries(notHere.map((rule) => [rule, { enabled: false }])) },
  )

  expect(result.violations.map((violation) => violation.id)).toEqual([])
})

test('mudar a etapa salva só depois de confirmar', async () => {
  const { bodiesOf } = await openContact(maria, [call])
  expect(screen.queryByRole('button', { name: 'Salvar etapa' })).not.toBeInTheDocument()

  await userEvent.selectOptions(screen.getByRole('combobox'), 'Visita')
  expect(await bodiesOf('PUT')).toEqual([])
  await userEvent.click(screen.getByRole('button', { name: 'Salvar etapa' }))

  await waitFor(() => expect(screen.queryByRole('button', { name: /Salv/ })).toBeNull())
  expect(screen.getByRole('combobox')).toHaveDisplayValue('Visita')
  expect(await bodiesOf('PUT')).toEqual([{ stage: 'Visit' }])
})

test('cliente perdido exige o motivo', async () => {
  const { bodiesOf } = await openContact(maria, [call])
  await userEvent.selectOptions(screen.getByRole('combobox'), 'Perdido')

  await userEvent.click(screen.getByRole('button', { name: 'Salvar etapa' }))
  expect(await bodiesOf('PUT')).toEqual([])
  await userEvent.type(screen.getByLabelText('Motivo da perda'), 'Desistiu')
  await userEvent.click(screen.getByRole('button', { name: 'Salvar etapa' }))

  await waitFor(() => expect(screen.queryByRole('button', { name: /Salv/ })).toBeNull())
  expect(screen.getByLabelText('Motivo da perda')).toHaveValue('Desistiu')
  expect(await bodiesOf('PUT')).toEqual([{ stage: 'Lost', lostReason: 'Desistiu' }])
})

test('com outra ação pendente, concluir é um toque só', async () => {
  const { bodiesOf } = await openContact(maria, [visit, call])

  await userEvent.click(within(itemOf(/Ligar/)).getByRole('button', { name: 'Concluir' }))

  expect(await screen.findByText('Encerradas (1)')).toBeInTheDocument()
  expect(await bodiesOf('PATCH')).toEqual([{ status: 'Done' }])
  expect(await bodiesOf('POST')).toEqual([])
})

test('concluir a única ação pede a próxima antes', async () => {
  const { bodiesOf } = await openContact(maria, [call])

  await userEvent.click(screen.getByRole('button', { name: 'Concluir' }))
  const form = screen.getByRole('form', { name: 'Antes de concluir, defina a próxima ação' })
  expect(await bodiesOf('PATCH')).toEqual([])
  await userEvent.selectOptions(within(form).getByLabelText('Tipo'), 'Retomar conversa')
  await userEvent.type(within(form).getByLabelText('Data'), '2099-04-01')
  await userEvent.click(within(form).getByRole('button', { name: 'Salvar ação' }))

  expect(await screen.findByText('Encerradas (1)')).toBeInTheDocument()
  expect(screen.queryByRole('form')).not.toBeInTheDocument()
  expect(await bodiesOf('POST')).toEqual([{ type: 'FollowUp', dueAt: '2099-04-01T09:00:00-03:00' }])
  expect(await bodiesOf('PATCH')).toEqual([{ status: 'Done' }])
})

test('cliente perdido pode ficar sem ação', async () => {
  const { bodiesOf } = await openContact({ ...maria, stage: 'Lost', lostReason: 'Desistiu' }, [
    call,
  ])

  await userEvent.click(screen.getByRole('button', { name: 'Cancelar ação' }))

  expect(await screen.findByText('Nenhuma ação pendente.')).toBeInTheDocument()
  expect(await bodiesOf('PATCH')).toEqual([{ status: 'Canceled' }])
})

test('anotar em ação atrasada não reenvia a data passada', async () => {
  const { bodiesOf } = await openContact(maria, [visit, call])
  await userEvent.click(within(itemOf(/Retomar/)).getByRole('button', { name: 'Remarcar' }))

  await userEvent.type(screen.getByLabelText('Observação'), 'Prefere à tarde')
  await userEvent.click(screen.getByRole('button', { name: 'Salvar ação' }))

  expect(await screen.findByText('Prefere à tarde')).toBeInTheDocument()
  expect(await bodiesOf('PATCH')).toEqual([{ note: 'Prefere à tarde' }])
})

test('remarcar envia a nova data no fuso de Fortaleza', async () => {
  const { bodiesOf } = await openContact(maria, [visit, call])
  await userEvent.click(within(itemOf(/Retomar/)).getByRole('button', { name: 'Remarcar' }))
  expect(screen.getByLabelText('Data')).toHaveValue('2020-03-11')

  await userEvent.clear(screen.getByLabelText('Data'))
  await userEvent.type(screen.getByLabelText('Data'), '2099-05-02')
  await userEvent.click(screen.getByRole('button', { name: 'Salvar ação' }))

  await waitFor(() => expect(screen.queryByRole('form')).not.toBeInTheDocument())
  expect(await bodiesOf('PATCH')).toEqual([{ dueAt: '2099-05-02T23:30:00-03:00' }])
})

test('recusa da API mantém o formulário aberto com o motivo', async () => {
  openApp(`/clientes/${maria.id}`, {
    'GET /api/auth/me': loggedIn,
    [`GET /api/contacts/${maria.id}`]: () =>
      Response.json({ contact: maria, conversation: {}, facts: [], nextActions: [call] }),
    [`POST /api/contacts/${maria.id}/next-actions`]: () =>
      Response.json(
        { title: 'Confira os dados enviados.', errors: { dueAt: ['Escolha outra data.'] } },
        { status: 400 },
      ),
  })
  await userEvent.click(await screen.findByRole('button', { name: 'Nova ação' }))
  await userEvent.type(screen.getByLabelText('Data'), '2020-01-01')

  await userEvent.click(screen.getByRole('button', { name: 'Salvar ação' }))

  await waitFor(() =>
    expect(screen.getByLabelText('Data')).toHaveAccessibleDescription('Escolha outra data.'),
  )
  expect(screen.getByLabelText('Data')).toHaveValue('2020-01-01')
})

test('perto da meia-noite, o dia é o de Fortaleza', () => {
  expect(toInputs('2027-03-11T02:59:00Z')).toEqual({ date: '2027-03-10', time: '23:59' })
  expect(toInputs('2027-03-11T03:00:00Z')).toEqual({ date: '2027-03-11', time: '00:00' })
})
