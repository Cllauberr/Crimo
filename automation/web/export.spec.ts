import { readFile } from 'node:fs/promises'
import { createServer } from 'node:http'
import type { AddressInfo } from 'node:net'
import type { Page } from '@playwright/test'
import { expectNoSideScroll, logIn } from '../support/screen'
import { expect, test } from '../support/test'

/** Toca no botão e devolve o arquivo que o navegador salvou. */
async function download(page: Page, button: string) {
  const [file] = await Promise.all([
    page.waitForEvent('download'),
    page.getByRole('button', { name: button }).click(),
  ])
  return { name: file.suggestedFilename(), text: await readFile(await file.path(), 'utf8') }
}

test('o corretor baixa os clientes e o histórico em planilha', async ({
  page,
  broker,
  session,
  customer,
}) => {
  await customer.say('Olá, procuro uma casa; tem "quintal"?')
  await customer.expectConversation(['Contact', 'Ai'])
  const maria = await customer.getContact()
  const jose = await session.createContact({ name: 'José Exemplo', phone: '88999990006' })
  await logIn(page, broker)
  await page.getByRole('link', { name: 'Clientes' }).click()
  await page.getByRole('link', { name: 'Baixar dados' }).click()
  await expectNoSideScroll(page)
  // Vazios, mas já na página: só assim o leitor de tela anuncia o primeiro "Baixando…".
  await expect(page.getByRole('status')).toHaveCount(2)

  const contacts = await download(page, 'Baixar clientes')

  expect(contacts.name).toBe('clientes.csv')
  // A marca do começo é o que faz o Excel mostrar os acentos.
  expect(contacts.text).toMatch(/^\uFEFF"Nome";"Telefone";"Origem";/)
  const lines = contacts.text.trimEnd().split('\r\n')
  expect(lines).toHaveLength(3)
  expect(lines[1]).toContain('"José Exemplo";"(88) 99999-0006"')
  expect(lines[1]).toContain(jose.id)
  expect(lines[2]).toContain('"Maria Exemplo";"(88) 99999-0001"')
  expect(lines[2]).toContain(maria.id)

  const history = await download(page, 'Baixar histórico')

  expect(history.name).toBe('historico.csv')
  expect(history.text).toMatch(/^\uFEFF"Nome";"Telefone";"Data";/)
  expect(history.text).toContain(
    `"Mensagem";"Cliente";"Recebida";"Olá, procuro uma casa; tem ""quintal""?";"${maria.id}"\r\n`,
  )
  expect(history.text).toContain('"Mensagem";"IA";')
  expect(history.text.endsWith('"\r\n')).toBe(true)
  await expect(page.getByText('Arquivo pronto.')).toBeVisible()
  await expectNoSideScroll(page)
})

test('sair em outra aba durante o download não deixa salvar o arquivo', async ({
  page,
  broker,
  session,
}) => {
  await session.createContact({ name: 'Ana Exemplo', phone: '88999990004' })
  const files: string[] = []
  page.on('download', (file) => files.push(file.suggestedFilename()))
  await logIn(page, broker)
  await page.goto('/clientes/baixar')
  // Segura o arquivo, já enviado pela API, até a sessão acabar.
  await page.route('**/api/exports/contacts', async (route) => {
    const response = await route.fetch()
    expect(response.status()).toBe(200)
    const otherTab = await page.context().newPage()
    await otherTab.goto('/hoje')
    await otherTab.getByRole('button', { name: 'Sair' }).click()
    await expect(otherTab.getByRole('button', { name: 'Entrar' })).toBeVisible()
    await route.fulfill({ response })
  })

  await page.getByRole('button', { name: 'Baixar clientes' }).click()

  await expect(page.getByRole('button', { name: 'Entrar' })).toBeVisible()
  expect(files).toEqual([])
})

test('download cortado no meio mostra o erro, não salva e deixa tentar de novo', async ({
  page,
  broker,
  session,
}) => {
  await session.createContact({ name: 'Ana Exemplo', phone: '88999990004' })
  // Faz o papel da API quando ela falha depois de já ter enviado o começo do arquivo.
  const brokenApi = createServer((_, response) => {
    response.writeHead(200, { 'Content-Type': 'text/csv; charset=utf-8' })
    response.write('"Nome";"Telefone"\r\n', () => response.destroy())
  })
  await new Promise<void>((resolve) => brokenApi.listen(0, '127.0.0.1', resolve))
  const { port } = brokenApi.address() as AddressInfo
  const files: string[] = []
  page.on('download', (file) => files.push(file.suggestedFilename()))
  await logIn(page, broker)
  await page.goto('/clientes/baixar')
  await page.route('**/api/exports/contacts', (route) =>
    route.continue({ url: `http://127.0.0.1:${port}/` }),
  )

  try {
    await page.getByRole('button', { name: 'Baixar clientes' }).click()

    await expect(page.getByRole('alert')).toContainText('não chegou inteiro e não foi salvo')
    expect(files).toEqual([])
  } finally {
    await page.unroute('**/api/exports/contacts')
    brokenApi.close()
  }

  const contacts = await download(page, 'Baixar clientes')

  expect(contacts.text).toContain('"Ana Exemplo"')
  await expect(page.getByRole('alert')).toBeHidden()
})
