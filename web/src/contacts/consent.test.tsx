import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import axe from 'axe-core'
import { expect, test } from 'vitest'
import { loggedIn, openApp } from '../test-app'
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
const task: NextAction = {
  id: 'tarefa',
  contactId: maria.id,
  type: 'BrokerTask',
  dueAt: '2099-03-11T12:00:00+00:00',
  note: 'Ligar',
  status: 'Pending',
}
const route = `/api/contacts/${maria.id}`

async function openContact(start: Contact, refusal?: Response) {
  let contact = start
  let actions = [task]
  const app = openApp(`/clientes/${maria.id}`, {
    'GET /api/auth/me': loggedIn,
    [`GET ${route}`]: () =>
      Response.json({
        contact,
        conversation: { control: 'Ai', windowClosesAt: null, openHandoff: null },
        facts: [],
        nextActions: actions,
      }),
    [`PUT ${route}/consent`]: async (request) => {
      if (refusal) return refusal
      contact = { ...contact, consent: ((await request.json()) as { status: 'Granted' }).status }
      return Response.json(contact)
    },
    [`PATCH /api/next-actions/${task.id}`]: () => {
      actions = [{ ...task, status: 'Done' }]
      return Response.json(actions[0])
    },
  })
  const section = within(await screen.findByRole('region', { name: 'Aceite de mensagens' }))
  const sent = () => app.requests.find((request) => request.method === 'PUT')?.json()
  return { section, sent }
}

test('registra o aceite com a origem e devolve o foco', async () => {
  const { section, sent } = await openContact(maria)
  expect(section.getByText(/Sem resposta registrada/)).toBeVisible()

  await userEvent.click(section.getByRole('button', { name: 'Registrar aceite' }))
  expect(section.getByRole('heading', { level: 3 })).toHaveFocus()
  await userEvent.click(section.getByRole('button', { name: 'Salvar' }))
  expect(await sent()).toBeUndefined()
  await userEvent.type(section.getByLabelText('Como ele respondeu'), 'Falou por telefone')
  await userEvent.click(section.getByRole('button', { name: 'Salvar' }))

  expect(await section.findByText('Aceitou receber mensagens.')).toBeVisible()
  expect(await sent()).toEqual({ status: 'Granted', origin: 'Falou por telefone' })
  await waitFor(() =>
    expect(section.getByRole('heading', { name: 'Aceite de mensagens' })).toHaveFocus(),
  )
  expect(section.queryByRole('button', { name: 'Registrar aceite' })).toBeNull()
  expect(section.getByRole('button', { name: 'Registrar recusa' })).toBeVisible()
})

test('a recusa avisa que cancela as retomadas, e voltar não registra nada', async () => {
  const { section, sent } = await openContact({ ...maria, consent: 'Granted' })

  await userEvent.click(section.getByRole('button', { name: 'Registrar recusa' }))
  expect(section.getByLabelText('Como ele respondeu')).toHaveAccessibleDescription(
    /retomadas marcadas serão canceladas/,
  )
  await userEvent.click(section.getByRole('button', { name: 'Voltar' }))

  expect(section.queryByRole('form')).toBeNull()
  expect(await sent()).toBeUndefined()
})

test('erro mantém o que foi escrito', async () => {
  const { section } = await openContact(
    maria,
    Response.json({ title: 'Erro', status: 500 }, { status: 500 }),
  )
  await userEvent.click(section.getByRole('button', { name: 'Registrar recusa' }))
  await userEvent.type(section.getByLabelText('Como ele respondeu'), 'Pediu')
  await userEvent.click(section.getByRole('button', { name: 'Salvar' }))

  expect(await section.findByRole('alert')).toBeVisible()
  expect(section.getByLabelText('Como ele respondeu')).toHaveValue('Pediu')
})

test('quem recusou pode ficar sem próxima ação e não recebe retomada', async () => {
  await openContact({ ...maria, consent: 'Revoked' })

  await userEvent.click(screen.getByRole('button', { name: 'Nova ação' }))
  const options = within(screen.getByLabelText('Tipo')).getAllByRole('option')
  expect(options.map((option) => option.textContent)).toEqual(['Tarefa'])
  await userEvent.click(screen.getByRole('button', { name: 'Voltar' }))
  await userEvent.click(screen.getByRole('button', { name: 'Concluir' }))

  expect(await screen.findByText('Nenhuma ação pendente.')).toBeVisible()
})

test('o aceite passa na verificação automática de acessibilidade', async () => {
  const { section } = await openContact(maria)
  await userEvent.click(section.getByRole('button', { name: 'Registrar aceite' }))
  const result = await axe.run(screen.getByRole('region', { name: 'Aceite de mensagens' }), {
    rules: { 'color-contrast': { enabled: false } },
  })
  expect(result.violations.map((violation) => violation.id)).toEqual([])
})
