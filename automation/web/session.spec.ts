import { expectNoSideScroll, logIn } from '../support/screen'
import { expect, test } from '../support/test'

test('sessão que cai com a ficha aberta avisa na entrada e volta para a ficha', async ({
  page,
  broker,
  session,
}) => {
  const contact = await session.createContact({ name: 'Ana Exemplo', phone: '88999990004' })
  const notice = page.getByText('Sua sessão terminou. Entre de novo para continuar.')
  await page.goto('/')
  await expect(page.getByLabel('E-mail')).toBeVisible()
  await expect(notice).toBeHidden()
  await logIn(page, broker)
  await page.goto(`/clientes/${contact.id}`)
  const heading = page.getByRole('heading', { name: 'Ana Exemplo', level: 1 })
  await expect(heading).toBeVisible()

  // Sem o cookie, a API recusa o próximo pedido, como faz com a sessão vencida.
  // A troca pelo comando não serve aqui: ela só aceita a senha digitada em um terminal.
  await page.context().clearCookies()
  // A ficha aberta procura novidades sozinha, sem ninguém tocar na tela.
  await expect(notice).toBeVisible({ timeout: 20_000 })

  await expect(page.getByRole('alert')).toHaveCount(1)
  await expect(page.getByText('Ana Exemplo')).toHaveCount(0)
  await expectNoSideScroll(page)

  await page.getByLabel('E-mail').fill(broker.email)
  await page.getByLabel('Senha').fill(broker.password)
  await page.getByRole('button', { name: 'Entrar' }).click()

  await expect(heading).toBeVisible()
  await expect(page).toHaveURL(new RegExp(`/clientes/${contact.id}$`))
  await expect(notice).toBeHidden()

  await page.getByRole('link', { name: 'Hoje' }).click()
  await page.getByRole('button', { name: 'Sair' }).click()

  await expect(page.getByLabel('E-mail')).toBeVisible()
  await expect(notice).toBeHidden()
})
