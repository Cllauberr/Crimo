import type { Page } from '@playwright/test'
import { apiUrl } from '../support/app'
import { createBroker } from '../support/broker'
import { expectNoSideScroll, logIn } from '../support/screen'
import { Session, type Schemas } from '../support/session'
import { expect, test } from '../support/test'

async function checkList(page: Page, lines: string[]) {
  await page.getByLabel('Lista de clientes').fill(lines.join('\n'))
  await page.getByRole('button', { name: 'Conferir lista' }).click()
  await expect(page.getByRole('heading', { name: 'Confira antes de importar' })).toBeFocused()
}

test('o corretor importa a lista, corrige a linha com erro e repete sem duplicar', async ({
  page,
  broker,
  session,
}) => {
  const listNames = async () => {
    const { items } = await session.call<Schemas['ContactPage']>('GET', '/api/contacts')
    return items.map(({ name }) => name).sort()
  }
  await session.createContact({ name: 'Ana Exemplo', phone: '88999990004' })
  await logIn(page, broker)
  await page.getByRole('link', { name: 'Clientes' }).click()
  await page.getByRole('link', { name: 'Importar clientes' }).click()
  await expectNoSideScroll(page)

  // O telefone da terceira linha tem o tamanho certo, e só a API sabe que ele não existe.
  const list = [
    'Nome\tTelefone',
    'Maria Exemplo\t(88) 99999-0001',
    'José Exemplo\t(88) 19999-0002',
    'Ana de Outro Jeito\t+55 88 99999-0004',
  ]
  await checkList(page, list)
  await expectNoSideScroll(page)
  expect(await listNames()).toEqual(['Ana Exemplo'])
  await page.getByRole('button', { name: 'Importar 3 clientes' }).click()

  await expect(page.getByText('1 cliente novo entrou.')).toBeVisible()
  await expect(page.getByText('1 já tinha cadastro ou estava repetido na lista.')).toBeVisible()
  const failures = page.getByRole('region', { name: 'Linhas que não entraram' })
  await expect(failures.getByRole('listitem')).toHaveText(
    /^José ExemploLinha 3 .*Informe o telefone com DDD\.$/,
  )
  await expectNoSideScroll(page)

  await page.getByRole('button', { name: 'Corrigir o que não entrou' }).click()
  const field = page.getByLabel('Lista de clientes')
  await field.fill((await field.inputValue()).replace('19999-0002', '99999-0002'))
  await page.getByRole('button', { name: 'Conferir lista' }).click()
  await page.getByRole('button', { name: 'Importar 1 cliente' }).click()
  await expect(page.getByText('1 cliente novo entrou.')).toBeVisible()

  await page.getByRole('button', { name: 'Importar outra lista' }).click()
  await checkList(page, list)
  await page.getByRole('button', { name: 'Importar 3 clientes' }).click()
  await expect(page.getByText('0 clientes novos entraram.')).toBeVisible()

  expect(await listNames()).toEqual(['Ana Exemplo', 'José Exemplo', 'Maria Exemplo'])
  await page.getByRole('link', { name: 'Ver clientes' }).click()
  await expect(page.getByRole('link', { name: /José Exemplo/ })).toBeVisible()
})

test('endereço em mais de uma linha não vira um cliente falso', async ({
  page,
  broker,
  session,
}) => {
  await logIn(page, broker)
  await page.goto('/clientes/importar')
  await checkList(page, [
    'Maria Exemplo,"Rua A, 10',
    '63700-000",88999990001',
    'João Exemplo,88999990002,"Rua B',
    'Crateús, 88999990009, recado"',
  ])
  await expectNoSideScroll(page)
  await page.getByRole('button', { name: 'Importar 1 cliente' }).click()

  await expect(page.getByText('1 cliente novo entrou.')).toBeVisible()
  await expect(page.getByText('2 linhas não entraram.')).toBeVisible()
  const { items } = await session.call<Schemas['ContactPage']>('GET', '/api/contacts')
  expect(items.map(({ name, phone }) => [name, phone])).toEqual([
    ['Maria Exemplo', '+5588999990001'],
  ])
})

test('a resposta se perde depois de gravar, e repetir não duplica', async ({
  page,
  broker,
  session,
}) => {
  await logIn(page, broker)
  await page.goto('/clientes/importar')
  await checkList(page, ['Maria Exemplo; 88999990001', 'João Exemplo; 88999990002'])
  await page.route('**/api/contacts/import', async (route) => {
    expect((await route.fetch()).status()).toBe(200)
    await route.abort('connectionreset')
  })
  await page.getByRole('button', { name: 'Importar 2 clientes' }).click()
  await expect(page.getByRole('alert')).toContainText('Não dá para saber se a lista entrou')
  await page.unroute('**/api/contacts/import')

  await page.getByRole('button', { name: 'Importar 2 clientes' }).click()

  await expect(page.getByText(/^2 já tinham cadastro.*tentativa que ficou sem/)).toBeVisible()
  const { items } = await session.call<Schemas['ContactPage']>('GET', '/api/contacts')
  expect(items).toHaveLength(2)
})

test('o arquivo que o sistema exporta volta pela importação, em outro corretor', async ({
  page,
  broker,
  session,
  playwright,
}) => {
  const other = await createOther()
  await other.createContact({ name: '=João; "Exemplo"', phone: '88999990002', source: 'Feira' })
  await other.createContact({ name: 'Ana Exemplo', phone: '+351912345678' })
  const file = await (await other.send('GET', '/api/exports/contacts')).body()
  await logIn(page, broker)
  await page.goto('/clientes/importar')

  await page
    .getByLabel('Ou escolha um arquivo CSV')
    .setInputFiles({ name: 'clientes.csv', mimeType: 'text/csv', buffer: file })
  await page.getByRole('button', { name: 'Importar 2 clientes' }).click()

  await expect(page.getByText('2 clientes novos entraram.')).toBeVisible()
  const { items } = await session.call<Schemas['ContactPage']>('GET', '/api/contacts')
  const summary = items.map(({ name, phone, source }) => [name, phone, source])
  expect(summary).toHaveLength(2)
  expect(summary).toContainEqual(['=João; "Exemplo"', '+5588999990002', 'Feira'])
  expect(summary).toContainEqual(['Ana Exemplo', '+351912345678', expect.any(String)])

  async function createOther() {
    const request = await playwright.request.newContext({ baseURL: apiUrl })
    return Session.open(request, await createBroker())
  }
})
