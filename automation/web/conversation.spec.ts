import { expectNoSideScroll, logIn } from '../support/screen'
import { expect, test } from '../support/test'

const property = {
  name: 'Residencial Exemplo',
  type: 'Casa',
  neighborhood: 'Bairro Exemplo',
  price: 100_000,
  isAvailable: true,
  notes: '2 quartos.',
}

/** A tela procura novidades a cada 10 segundos, e a IA espera 4 antes de responder. */
const waiting = { timeout: 30_000 }

test('fluxo 2: a mensagem do cliente recebe resposta e vira registro na ficha', async ({
  page,
  broker,
  customer,
}) => {
  await customer.say('Oi, quero comprar uma casa aqui em Crateús')
  await logIn(page, broker)
  await page.getByRole('link', { name: 'Clientes', exact: true }).click()
  await page.getByRole('link', { name: /Maria Exemplo/ }).click()

  const conversation = page.getByRole('region', { name: 'Conversa' })
  await expect(conversation).toContainText('quero comprar uma casa')
  await expect(conversation).toContainText('Você já tem algum valor para dar de entrada?', waiting)

  const facts = page.getByRole('region', { name: 'O que já sabemos' })
  await expect(facts).toContainText('Comprar uma casa', waiting)
  await expect(facts).toContainText('Crateús')
  await expect(page.getByText('A IA responde este cliente.')).toBeVisible()
  await expectNoSideScroll(page)
})

test('fluxo 3: o desconto vai para o corretor, que responde e devolve à IA', async ({
  page,
  broker,
  customer,
  session,
}) => {
  // Espera de propósito pelo silêncio da IA e por três atualizações da tela.
  test.slow()
  await session.call('POST', '/api/properties', property)
  await customer.say('Faz um desconto?')
  await customer.expectConversation(['Contact', 'Ai'])
  await logIn(page, broker)
  await expect(page.getByRole('heading', { name: 'Conversas transferidas (1)' })).toBeVisible()
  await expectNoSideScroll(page)
  await page.getByRole('link', { name: /Maria Exemplo/ }).click()

  await page.getByLabel('Sua mensagem').fill('Vamos conversar, posso te ligar?')
  await page.getByRole('button', { name: 'Enviar', exact: true }).click()

  const conversation = page.getByRole('region', { name: 'Conversa' })
  await expect(conversation).toContainText('Vamos conversar, posso te ligar?')
  await expect(page.getByText('Você responde este cliente.')).toBeVisible()

  // Com o corretor no comando, a IA fica em silêncio até para uma pergunta que ela sabe responder.
  await customer.say('Quanto custa o Residencial Exemplo?')
  await page.waitForTimeout(8_000)
  await customer.expectConversation(['Contact', 'Ai', 'Broker', 'Contact'])

  await page.getByRole('button', { name: 'Devolver à IA' }).click()
  await expect(page.getByText('A IA responde este cliente.')).toBeVisible()
  await customer.say('Quanto custa mesmo o Residencial Exemplo?')

  const answer = await customer.expectConversation([
    'Contact',
    'Ai',
    'Broker',
    'Contact',
    'Contact',
    'Ai',
  ])
  expect(answer).toContain('R$ 100.000,00')
  await expect(conversation).toContainText('R$ 100.000,00', waiting)
  await page.getByRole('link', { name: 'Hoje' }).click()
  await expect(page.getByRole('heading', { name: /Conversas transferidas/ })).toBeHidden()
})
