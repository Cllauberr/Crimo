import { expect, type Page } from '@playwright/test'
import type { Broker } from './broker'

/** Entra pela tela, como o corretor. */
export async function logIn(page: Page, { email, password }: Broker) {
  await page.goto('/')
  await page.getByLabel('E-mail').fill(email)
  await page.getByLabel('Senha').fill(password)
  await page.getByRole('button', { name: 'Entrar' }).click()
  await expect(page.getByRole('heading', { name: 'Hoje', level: 1 })).toBeVisible()
}

/** Nada pode passar da largura da tela (RNF-005). */
export async function expectNoSideScroll(page: Page) {
  const width = await page.evaluate(() => [
    document.documentElement.scrollWidth,
    document.documentElement.clientWidth,
  ])
  expect(width[0], 'largura do conteúdo').toBeLessThanOrEqual(width[1]!)
}
