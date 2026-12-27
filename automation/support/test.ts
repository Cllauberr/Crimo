import { test as base } from '@playwright/test'
import { createBroker, type Broker } from './broker'
import { Session } from './session'

type Fixtures = { broker: Broker; session: Session }

export const test = base.extend<Fixtures>({
  broker: async ({}, use) => use(await createBroker()),
  session: async ({ request, broker }, use) => use(await Session.open(request, broker)),
})

export { expect } from '@playwright/test'
