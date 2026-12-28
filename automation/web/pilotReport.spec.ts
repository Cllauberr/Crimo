import type { Page } from '@playwright/test'
import { expectNoSideScroll, logIn } from '../support/screen'
import type { Schemas } from '../support/session'
import { expect, test } from '../support/test'

/** Os números, na ordem da tela, sem os nomes e as explicações. */
const valuesOf = (page: Page) => page.locator('dt + dd')

test('os indicadores começam vazios e mostram o que a API contou', async ({
  page,
  broker,
  session,
  customer,
}) => {
  await logIn(page, broker)
  const link = page.getByRole('link', { name: 'Ver indicadores' })
  await link.focus()
  await page.keyboard.press('Enter')
  const nobody = ['Nenhum cliente', 'Nenhum cliente', 'Nenhum cliente']
  await expect(valuesOf(page)).toHaveText([...nobody, 'Nenhum dia', 'Ainda sem dados'])
  await expectNoSideScroll(page)

  await customer.say('Olá, procuro uma casa')
  await customer.expectConversation(['Contact', 'Ai'])
  await session.createContact({ name: 'José Exemplo', phone: '88999990006' })
  await page.getByRole('link', { name: 'Voltar para hoje' }).click()
  await link.click()

  // A IA respondeu a quem escreveu primeiro, e o corretor cadastrou alguém hoje.
  const { medianFirstResponseSeconds } = await session.call<Schemas['PilotReport']>(
    'GET',
    '/api/reports/pilot',
  )
  expect(medianFirstResponseSeconds).not.toBeNull()
  const seconds = Math.round(medianFirstResponseSeconds!)
  const time =
    medianFirstResponseSeconds! < 1
      ? 'Menos de 1 segundo'
      : `${seconds} ${seconds === 1 ? 'segundo' : 'segundos'}`
  await expect(valuesOf(page)).toHaveText([...nobody, '1 dia', time])
  await expectNoSideScroll(page)
})
