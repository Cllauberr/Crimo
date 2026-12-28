import { expectNoSideScroll, logIn } from '../support/screen'
import { expect, test } from '../support/test'

test('excluir os dados do cliente tira ele da lista e da ficha', async ({
  page,
  broker,
  session,
}) => {
  const contact = await session.createContact({ name: 'Ana Exemplo', phone: '88999990004' })
  await session.createContact({ name: 'Bia Exemplo', phone: '88999990005' })
  await logIn(page, broker)
  await page.goto(`/clientes/${contact.id}`)

  await page.getByRole('button', { name: 'Excluir dados do cliente' }).click()
  await expect(
    page.getByRole('heading', { name: 'Excluir os dados deste cliente?' }),
  ).toBeInViewport()
  await expectNoSideScroll(page)
  await page.getByRole('button', { name: 'Excluir de vez' }).click()

  const notice = page.getByText('Os dados do cliente foram excluídos.')
  await expect(notice).toBeInViewport()
  await expect(notice).toBeFocused()
  await expect(page.getByText('Bia Exemplo')).toBeVisible()
  await expect(page.getByText('Ana Exemplo')).toBeHidden()

  await page.reload()

  await expect(page.getByText('Bia Exemplo')).toBeVisible()
  await expect(notice).toBeHidden()

  await page.goto(`/clientes/${contact.id}`)

  await expect(page.getByRole('alert')).toBeVisible()
  await expect(page.getByText('Ana Exemplo')).toBeHidden()
})
