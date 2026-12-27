import { expect, test } from '../support/test'

test('mensagem com assinatura errada não entra', async ({ customer, session }) => {
  const response = await customer.send('oi', { secret: 'outro segredo' })

  expect(response.status()).toBe(401)
  expect(await session.call('GET', '/api/contacts')).toMatchObject({ items: [] })
})

test('a mesma mensagem entregue duas vezes vale uma', async ({ customer }) => {
  const id = `wamid.repetida.${crypto.randomUUID()}`

  expect((await customer.send('oi', { id })).status()).toBe(200)
  expect((await customer.send('oi', { id })).status()).toBe(200)

  await customer.expectConversation(['Contact', 'Ai'])
})

test('com a IA desligada, a mensagem espera o corretor sem resposta', async ({
  customer,
  session,
}) => {
  await session.call('PUT', '/api/settings/ai', { isEnabled: false })

  await customer.say('oi')

  await expect
    .poll(async () => (await session.getDay()).handoffs.map(({ handoff }) => handoff.reason), {
      timeout: 30_000,
    })
    .toEqual(['AiDisabled'])
  await customer.expectConversation(['Contact'])
})
