import { test as base } from '@playwright/test'
import { apiUrl } from './app'
import { createBroker, type Broker } from './broker'
import { Customer } from './customer'
import { Session } from './session'

type Fixtures = { broker: Broker; session: Session; customer: Customer }

export const test = base.extend<Fixtures>({
  broker: async ({}, use) => use(await createBroker()),
  // Conexão própria: a do navegador guardaria a sessão e pularia a entrada pela tela.
  session: async ({ playwright, broker }, use) => {
    const request = await playwright.request.newContext({ baseURL: apiUrl })
    await use(await Session.open(request, broker))
    await request.dispose()
  },
  customer: async ({ request, broker, session }, use) =>
    use(await Customer.create(request, broker, session)),
})

export { expect } from '@playwright/test'
