import { connectNumber } from '../support/customer'
import { expectNoSideScroll, logIn } from '../support/screen'
import type { Schemas } from '../support/session'
import { expect, test } from '../support/test'

const longText = [
  'Olá! Aqui é o assistente virtual do corretor.',
  '',
  '<b>Há um tempo</b> conversamos sobre imóveis. '.repeat(12),
  `https://exemplo.test/${'imovel'.repeat(20)}`,
  '',
  'Se não quiser mais receber mensagens, é só avisar.',
].join('\n')

for (const [state, answer] of [
  ['com a mensagem', { json: { body: longText } }],
  ['com erro', { status: 409, json: { title: 'Ainda não dá para enviar.', status: 409 } }],
] as const) {
  test(`a lista de clientes antigos fica parada quando a resposta chega ${state}`, async ({
    page,
    broker,
    session,
  }) => {
    await connectNumber(broker)
    const contacts = [
      { name: 'Ana Exemplo', phone: '88999990005' },
      { name: 'José Exemplo', phone: '88999990006' },
    ]
    await session.call('POST', '/api/contacts/import', { contacts })
    const { items } = await session.call<Schemas['ContactPage']>('GET', '/api/contacts')
    const ana = items.find((contact) => contact.name === 'Ana Exemplo')!
    await session.call('PUT', `/api/contacts/${ana.id}/consent`, {
      status: 'Granted',
      origin: 'Falou por telefone',
    })
    let release!: () => void
    const released = new Promise<void>((resolve) => (release = resolve))
    await page.route('**/api/reactivation/template', async (route) => {
      await released
      await route.fulfill(answer)
    })
    await logIn(page, broker)
    await page.getByRole('link', { name: 'Clientes', exact: true }).click()
    await page.getByRole('link', { name: 'Retomar clientes antigos' }).click()
    const ready = page.getByRole('checkbox', { name: 'Ana Exemplo' })
    // Fica abaixo do botão, então mostra também se ele mudou de altura.
    const waiting = page.getByRole('link', { name: /José Exemplo/ })
    await ready.check()
    await expect(waiting).toBeVisible()
    await expect(page.getByRole('button', { name: 'Carregando a mensagem…' })).toBeDisabled()
    const findPositions = async () => [await ready.boundingBox(), await waiting.boundingBox()]
    const before = await findPositions()

    release()

    const review = page.getByRole('button', { name: 'Retomar 1 cliente' })
    await expect(review).toBeEnabled()
    expect(await findPositions()).toEqual(before)

    await review.click()

    if (state === 'com erro') {
      await expect(page.getByRole('alert')).toContainText('o envio não é liberado')
      await expect(page.getByRole('button', { name: 'Enviar', exact: true })).toBeHidden()
      return
    }

    // `innerText` traz as linhas como aparecem na tela.
    expect(await page.getByRole('blockquote').innerText()).toBe(longText)
    for (const width of [320, 344, 412, 1280]) {
      await page.setViewportSize({ width, height: 800 })
      await expectNoSideScroll(page)
    }
    await expect(page.getByRole('button', { name: 'Enviar', exact: true })).toBeEnabled()
  })
}
