import { advanceToTomorrowMorning } from '../support/clock'
import { expectNoSideScroll, logIn } from '../support/screen'
import type { Schemas } from '../support/session'
import { expect, test } from '../support/test'

test('os indicadores contam quem voltou depois da retomada e foi para Visita', async ({
  page,
  request,
  broker,
  session,
  customer,
}) => {
  test.slow()
  await advanceToTomorrowMorning(request)
  await session.logIn()
  const { name, phone } = customer
  await session.call('POST', '/api/contacts/import', { contacts: [{ name, phone }] })
  const { id } = await customer.getContact()
  await session.call('PUT', `/api/contacts/${id}/consent`, {
    status: 'Granted',
    origin: 'Falou por telefone',
  })
  const { body } = await session.call<Schemas['ReactivationTemplate']>(
    'GET',
    '/api/reactivation/template',
  )
  await session.call('POST', '/api/reactivation/batches', { contactIds: [id], templateBody: body })
  await expect
    .poll(
      async () =>
        (await session.call<Schemas['Batch']>('GET', '/api/reactivation/batches/latest')).status,
      { timeout: 30_000 },
    )
    .toBe('Finished')
  await customer.say('Oi, ainda procuro uma casa')
  await customer.expectConversation(['Ai', 'Contact', 'Ai'])
  // Outro dia de uso.
  await advanceToTomorrowMorning(request)
  await session.logIn()
  await session.call('PUT', `/api/contacts/${id}/stage`, { stage: 'Visit' })

  await logIn(page, broker)
  await page.getByRole('link', { name: 'Ver indicadores' }).click()

  // Sem tempo de resposta: quem começou a conversa foi a mensagem de retomada.
  const values = page.locator('dt + dd')
  await expect(values).toHaveText([
    '1 cliente',
    '1 cliente',
    'Nenhum cliente',
    '2 dias',
    'Ainda sem dados',
  ])
  await expectNoSideScroll(page)

  await session.call('PUT', `/api/contacts/${id}/stage`, { stage: 'Negotiation' })
  await page.getByRole('link', { name: 'Voltar para hoje' }).click()
  await page.getByRole('link', { name: 'Ver indicadores' }).click()

  await expect(values.nth(2)).toHaveText('1 cliente')
})
