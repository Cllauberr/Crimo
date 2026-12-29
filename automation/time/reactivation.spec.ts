import type { APIRequestContext } from '@playwright/test'
import { advanceTo, advanceToTomorrowMorning } from '../support/clock'
import { connectNumber, type Customer } from '../support/customer'
import { expectNoSideScroll, logIn } from '../support/screen'
import type { Schemas, Session } from '../support/session'
import { expect, test } from '../support/test'

/** A tela procura novidades a cada 10 segundos. */
const waiting = { timeout: 30_000 }

test.beforeEach(async ({ request, session }) => {
  test.slow()
  await advanceToTomorrowMorning(request)
  await session.logIn()
})

/** O cliente combina com a IA de voltar a conversar em dois meses. */
async function agreeFollowUp(customer: Customer, session: Session) {
  await customer.say('agora não dá. me chama daqui a 2 meses')
  await customer.expectConversation(['Contact', 'Ai'])
  await customer.say('pode sim')
  await customer.expectConversation(['Contact', 'Ai', 'Contact', 'Ai'])
  return findFollowUp(customer, session)
}

async function findFollowUp(customer: Customer, session: Session) {
  const { id } = await customer.getContact()
  const { nextActions } = await session.getContact(id)
  const followUps = nextActions.filter((action) => action.type === 'FollowUp')
  expect(followUps).toHaveLength(1)
  return followUps[0]!
}

/** Um minuto depois da hora marcada, com a sessão aberta de novo. */
async function waitUntilDue(request: APIRequestContext, session: Session, dueAt: string) {
  await advanceTo(request, new Date(new Date(dueAt).getTime() + 60_000))
  await session.logIn()
}

test('fluxo 4: a retomada combinada sai sozinha na data', async ({
  page,
  request,
  broker,
  customer,
  session,
}) => {
  const followUp = await agreeFollowUp(customer, session)
  expect(followUp).toMatchObject({ status: 'Pending' })
  expect((await customer.getContact()).consent).toBe('Granted')

  await waitUntilDue(request, session, followUp.dueAt)

  const sent = await customer.expectConversation(['Contact', 'Ai', 'Contact', 'Ai', 'Ai'])
  expect(sent).toContain('Podemos continuar nossa conversa')
  expect((await findFollowUp(customer, session)).status).toBe('Done')

  await logIn(page, broker)
  await page.getByRole('link', { name: 'Clientes', exact: true }).click()
  await page.getByRole('link', { name: /Maria Exemplo/ }).click()
  await expect(page.getByRole('region', { name: 'Conversa' })).toContainText(
    'Podemos continuar nossa conversa',
  )
})

test('fluxo 5: quem pede para parar não recebe mais nada', async ({
  page,
  request,
  broker,
  customer,
  session,
}) => {
  const followUp = await agreeFollowUp(customer, session)

  await customer.say('para de me mandar msg por favor')
  await expect
    .poll(async () => (await customer.getContact()).consent, { timeout: 30_000 })
    .toBe('Revoked')
  expect((await findFollowUp(customer, session)).status).toBe('Canceled')

  await waitUntilDue(request, session, followUp.dueAt)
  await page.waitForTimeout(5_000)
  await customer.expectConversation(['Contact', 'Ai', 'Contact', 'Ai', 'Contact'])

  await logIn(page, broker)
  await page.getByRole('link', { name: 'Clientes', exact: true }).click()
  await page.getByRole('link', { name: /Maria Exemplo/ }).click()
  await expect(page.getByText('Pediu para não receber mensagens.')).toBeVisible()
  await expectNoSideScroll(page)
})

test('o corretor retoma pela tela um cliente antigo que aceitou, e só ele', async ({
  page,
  broker,
  session,
}) => {
  await connectNumber(broker)
  const contacts = [
    { name: 'Ana Exemplo', phone: '88999990005' },
    { name: 'José Exemplo', phone: '88999990006' },
  ]
  await session.call('POST', '/api/contacts/import', { contacts })
  const { items } = await session.call<{ items: { id: string; name: string }[] }>(
    'GET',
    '/api/contacts',
  )
  const ana = items.find((contact) => contact.name === 'Ana Exemplo')!
  await session.call('PUT', `/api/contacts/${ana.id}/consent`, {
    status: 'Granted',
    origin: 'Falou por telefone',
  })
  await logIn(page, broker)
  await page.getByRole('link', { name: 'Clientes', exact: true }).click()
  await page.getByRole('link', { name: 'Retomar clientes antigos' }).click()

  await expect(page.getByRole('region', { name: 'Falta o aceite' })).toContainText('José Exemplo')
  await expect(page.getByRole('checkbox')).toHaveCount(1)
  await page.getByRole('checkbox', { name: 'Ana Exemplo' }).check()
  await page.getByRole('button', { name: 'Retomar 1 cliente' }).click()
  const read = await page.getByRole('blockquote').textContent()
  expect(read).toContain('procurando')
  await page.getByRole('button', { name: 'Enviar', exact: true }).click()

  await expect(page.getByText('Mensagens enviadas: 1 de 1.')).toBeVisible(waiting)
  const received = await session.call<Schemas['MessagePage']>(
    'GET',
    `/api/contacts/${ana.id}/messages`,
  )
  expect(received.items.map((message) => message.body)).toEqual([read])
  await expectNoSideScroll(page)
})
