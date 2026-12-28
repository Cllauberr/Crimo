import { expectNoSideScroll, logIn } from '../support/screen'
import { expect, test } from '../support/test'

test('fluxo 1: entrar, ver a lista do dia e abrir a ficha', async ({ page, broker, session }) => {
  const contact = await session.createContact({
    name: 'Maria Aparecida Exemplo de Nome Comprido',
    phone: '88999990001',
  })
  const { date } = await session.getDay()
  await session.call('POST', `/api/contacts/${contact.id}/next-actions`, {
    type: 'BrokerTask',
    dueAt: `${date}T23:59:00-03:00`,
    note: 'Ligar para combinar a visita',
  })

  await logIn(page, broker)

  const item = page.getByRole('link', { name: /Maria Aparecida/ })
  await expect(page.getByRole('heading', { name: 'Para hoje (1)' })).toBeVisible()
  await expect(item).toContainText('Ligar para combinar a visita')
  await expectNoSideScroll(page)

  await item.click()

  await expect(page.getByRole('heading', { name: /Maria Aparecida/, level: 1 })).toBeVisible()
  await expect(page.getByText('(88) 99999-0001')).toBeVisible()
  await expectNoSideScroll(page)
})

test('o link dos indicadores não muda de lugar quando a lista chega', async ({
  page,
  broker,
  session,
}) => {
  const contact = await session.createContact({ name: 'Bia Exemplo', phone: '88999990004' })
  const { date } = await session.getDay()
  await session.call('POST', `/api/contacts/${contact.id}/next-actions`, {
    type: 'BrokerTask',
    dueAt: `${date}T23:59:00-03:00`,
    note: 'Mandar o endereço',
  })
  let release!: () => void
  const released = new Promise<void>((resolve) => (release = resolve))
  for (const path of ['**/api/day', '**/api/settings/ai']) {
    await page.route(path, async (route) => {
      await released
      await route.continue()
    })
  }
  await logIn(page, broker)
  await expect(page.getByText('Carregando…')).toBeVisible()
  const link = page.getByRole('link', { name: 'Ver indicadores' })
  const before = await link.boundingBox()
  expect(before).not.toBeNull()

  release()

  await expect(page.getByText('IA ligada.')).toBeVisible()
  await expect(page.getByRole('link', { name: /Bia Exemplo/ })).toBeVisible()
  expect(await link.boundingBox()).toEqual(before)
  await expectNoSideScroll(page)
})

for (const isEnabled of [true, false]) {
  const state = isEnabled ? 'ligada' : 'desligada'
  test(`a lista não muda de lugar quando chega que a IA está ${state}`, async ({
    page,
    broker,
    session,
  }) => {
    const contact = await session.createContact({ name: 'Bia Exemplo', phone: '88999990004' })
    const { date } = await session.getDay()
    await session.call('POST', `/api/contacts/${contact.id}/next-actions`, {
      type: 'BrokerTask',
      dueAt: `${date}T23:59:00-03:00`,
      note: 'Mandar o endereço',
    })
    let release!: () => void
    const released = new Promise<void>((resolve) => (release = resolve))
    await page.route('**/api/settings/ai', async (route) => {
      await released
      await route.fulfill({ json: { isEnabled } })
    })
    await logIn(page, broker)
    const item = page.getByRole('link', { name: /Bia Exemplo/ })
    await expect(item).toBeVisible()
    const before = await item.boundingBox()

    release()

    await expect(page.getByText(`IA ${state}.`)).toBeVisible()
    expect(await item.boundingBox()).toEqual(before)
    await expectNoSideScroll(page)
  })
}

// Cada aparelho tem a sua letra, e o texto muda de linha em outro ponto. O espaço entre as letras
// vale também onde a família pedida não existe.
const letters = [
  'body { font-family: Arial, sans-serif }',
  'body { font-family: Verdana, sans-serif }',
  'body { font-family: Georgia, serif }',
  'body { letter-spacing: 0.04em }',
  'body { letter-spacing: 0.08em }',
  'html { font-size: 125% }',
  'html { font-size: 200% }',
]

for (const [state, answer] of [
  ['IA ligada.', { json: { isEnabled: true } }],
  ['IA desligada.', { json: { isEnabled: false } }],
  ['Não deu para ver se a IA está ligada.', { status: 500, json: { title: 'Erro', status: 500 } }],
] as const) {
  test(`com qualquer letra, a lista fica parada quando chega: ${state}`, async ({
    page,
    broker,
    session,
  }) => {
    const contact = await session.createContact({ name: 'Bia Exemplo', phone: '88999990004' })
    const { date } = await session.getDay()
    await session.call('POST', `/api/contacts/${contact.id}/next-actions`, {
      type: 'BrokerTask',
      dueAt: `${date}T23:59:00-03:00`,
      note: 'Mandar o endereço',
    })
    let release!: () => void
    const released = new Promise<void>((resolve) => (release = resolve))
    await page.route('**/api/settings/ai', async (route) => {
      await released
      await route.fulfill(answer)
    })
    await logIn(page, broker)
    const item = page.getByRole('link', { name: /Bia Exemplo/ })
    await expect(item).toBeVisible()
    await page.evaluate(() => {
      document.head.append(Object.assign(document.createElement('style'), { id: 'letter' }))
    })
    const findPositions = async () => {
      const positions: Record<string, number> = {}
      for (const width of [344, 360, 375, 390, 412, 1280]) {
        await page.setViewportSize({ width, height: 800 })
        for (const letter of letters) {
          await page.evaluate((css) => {
            document.getElementById('letter')!.textContent = css
          }, letter)
          positions[`${width} px, ${letter}`] = (await item.boundingBox())!.y
        }
      }
      return positions
    }
    const before = await findPositions()

    release()

    await expect(page.getByText(state)).toBeVisible()
    expect(await findPositions()).toEqual(before)
  })
}

test('a tarefa concluída na ficha sai da lista do dia', async ({ page, broker, session }) => {
  const contact = await session.createContact({ name: 'João Exemplo', phone: '88999990002' })
  const { date } = await session.getDay()
  await session.call('POST', `/api/contacts/${contact.id}/next-actions`, {
    type: 'BrokerTask',
    dueAt: `${date}T23:59:00-03:00`,
    note: 'Enviar fotos',
  })
  await logIn(page, broker)
  await page.getByRole('link', { name: /João Exemplo/ }).click()

  await page
    .getByRole('listitem')
    .filter({ hasText: 'Enviar fotos' })
    .getByRole('button', { name: /Concluir/ })
    .click()
  await page.getByRole('link', { name: 'Hoje' }).click()

  await expect(page.getByText('Nada atrasado e nada para hoje.')).toBeVisible()
})

test('senha errada não entra e explica o que houve', async ({ page, broker }) => {
  await page.goto('/hoje')
  await page.getByLabel('E-mail').fill(broker.email)
  await page.getByLabel('Senha').fill('senha errada 123')
  await page.getByRole('button', { name: 'Entrar' }).click()

  await expect(page.getByRole('alert')).toBeVisible()
  await expect(page.getByLabel('E-mail')).toHaveValue(broker.email)
  await expectNoSideScroll(page)
})

test('depois de sair, voltar no navegador não mostra os clientes', async ({
  page,
  broker,
  session,
}) => {
  await session.createContact({ name: 'Ana Exemplo', phone: '88999990003' })
  await logIn(page, broker)
  await page.getByRole('link', { name: 'Clientes', exact: true }).click()
  await expect(page.getByText('Ana Exemplo')).toBeVisible()
  await page.getByRole('link', { name: 'Hoje' }).click()

  await page.getByRole('button', { name: 'Sair' }).click()
  await expect(page.getByRole('button', { name: 'Entrar' })).toBeVisible()
  await page.goBack()

  await expect(page.getByRole('button', { name: 'Entrar' })).toBeVisible()
  await expect(page.getByText('Ana Exemplo')).toBeHidden()
})
