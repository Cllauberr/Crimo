import type { Schemas } from '../support/session'
import { expect, test } from '../support/test'

const maria = { name: 'Maria Exemplo', phone: '(88) 99999-0001', source: 'Indicação' }

test('sem entrar, nenhuma rota do corretor responde', async ({ request }) => {
  const paths = [
    '/api/auth/me',
    '/api/day',
    '/api/contacts',
    '/api/properties',
    '/api/faqs',
    '/api/settings/ai',
    '/api/reactivation/candidates',
    '/api/reactivation/template',
    '/api/exports/contacts',
    '/api/exports/history',
    '/api/reports/pilot',
  ]

  for (const path of paths) {
    expect((await request.get(path)).status(), path).toBe(401)
  }
})

test('senha errada não entra e não diz se o e-mail existe', async ({ request, broker }) => {
  const attempts = [
    { email: broker.email, password: 'senha errada 123' },
    { email: 'ninguem@exemplo.test', password: broker.password },
  ]
  const answers = []

  for (const data of attempts) {
    const response = await request.post('/api/auth/login', { data })
    const { title } = (await response.json()) as Schemas['Problem']
    answers.push([response.status(), title])
  }

  expect(answers[0]?.[0]).toBe(401)
  expect(answers[1]).toEqual(answers[0])
  expect((await request.get('/api/day')).status()).toBe(401)
})

test('fluxo 1: entrar, ver a lista do dia e abrir a ficha', async ({ session }) => {
  const contact = await session.createContact(maria)
  const { date, actions } = await session.getDay()
  expect(actions).toEqual([])

  await session.call('POST', `/api/contacts/${contact.id}/next-actions`, {
    type: 'BrokerTask',
    dueAt: `${date}T23:59:00-03:00`,
    note: 'Ligar para combinar a visita',
  })

  const today = await session.getDay()
  expect(today.actions).toHaveLength(1)
  expect(today.actions[0]).toMatchObject({
    contact: { id: contact.id, name: 'Maria Exemplo', phone: '+5588999990001' },
    action: { note: 'Ligar para combinar a visita', status: 'Pending' },
    isOverdue: false,
  })
  const detail = await session.getContact(contact.id)
  expect(detail.contact).toMatchObject({ stage: 'New', consent: 'Unknown', source: 'Indicação' })
  expect(detail.nextActions).toHaveLength(2)
})

test('o mesmo telefone escrito de outro jeito leva ao cadastro que já existe', async ({
  session,
}) => {
  const contact = await session.createContact(maria)

  const response = await session.send('POST', '/api/contacts', {
    name: 'Outra Maria',
    phone: '+55 88 9999-0001',
  })

  expect(response.status()).toBe(409)
  expect(await response.json()).toMatchObject({ contactId: contact.id })
})

test('sem o código contra pedido forjado, nada é gravado', async ({ session }) => {
  const response = await session.send('POST', '/api/contacts', maria, '')

  expect(response.status()).toBe(400)
  expect(await response.json()).toMatchObject({
    title: 'A sessão desta tela expirou. Atualize a página.',
  })
  expect(await session.call('GET', '/api/contacts')).toEqual({ items: [], nextCursor: null })
})

test('depois de sair, a sessão não vale mais', async ({ session }) => {
  expect((await session.send('POST', '/api/auth/logout')).ok()).toBe(true)

  expect((await session.send('GET', '/api/day')).status()).toBe(401)
})
