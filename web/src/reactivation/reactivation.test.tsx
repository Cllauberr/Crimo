import { act, fireEvent, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, test } from 'vitest'
import type { Contact } from '../contacts/contacts'
import { loggedIn, openApp } from '../test-app'
import type { Batch, Candidate } from './reactivation'

const contact = (number: number, name: string): Contact => ({
  id: `0197a1c0-0000-7000-8000-${String(number).padStart(12, '0')}`,
  name,
  phone: '+5588999990001',
  source: 'Importação',
  stage: 'New',
  lostReason: null,
  consent: 'Granted',
  lastMessageAt: null,
})
const candidate = (number: number, name: string, obstacle: string | null = null): Candidate => ({
  contact: contact(number, name),
  lastTopic: 'Comprar, Casa',
  canSend: obstacle === null,
  obstacle,
})
const maria = candidate(1, 'Maria Exemplo')
const joao = candidate(2, 'João Exemplo')
const ana = candidate(3, 'Ana Exemplo', 'A conversa está com você.')
const jose = candidate(4, 'José Exemplo', 'Falta registrar o aceite.')

const templateBody = 'Olá! Você ainda procura imóvel?\n\n<b>Se não quiser</b> mensagens, avise.'
const template = () => Response.json({ body: templateBody })
const problem = (status: number, title: string, detail?: string) =>
  Response.json({ title, detail, status }, { status })

const page = (items: Candidate[]) => Response.json({ items, nextCursor: null })
const noBatch = () => new Response(null, { status: 204 })
const batchOf = (status: Batch['status'], items: Batch['items']): Batch => ({
  id: maria.contact.id,
  status,
  createdAt: '2027-03-11T12:00:00Z',
  items,
})

/** Responde cada uma das duas listas conforme o aceite pedido. */
const lists = (granted: () => Candidate[], unknown: Candidate[] = []) => ({
  'GET /api/auth/me': loggedIn,
  'GET /api/reactivation/batches/latest': noBatch,
  'GET /api/reactivation/template': template,
  'GET /api/reactivation/candidates': (request: Request) =>
    page(new URL(request.url).searchParams.get('consent') === 'Granted' ? granted() : unknown),
})
const sentTo = (requests: Request[]) =>
  Promise.all(requests.filter(({ method }) => method === 'POST').map((request) => request.json()))

test('separa quem aceitou de quem falta o aceite', async () => {
  openApp(
    '/clientes/antigos',
    lists(() => [maria, ana], [jose]),
  )

  const ready = await screen.findByRole('region', { name: 'Aceitaram receber mensagens' })
  const waiting = await screen.findByRole('region', { name: 'Falta o aceite' })

  expect(within(ready).getByRole('checkbox', { name: 'Maria Exemplo' })).toBeEnabled()
  expect(within(ready).getByRole('checkbox', { name: 'Ana Exemplo' })).toBeDisabled()
  expect(within(ready).getByRole('checkbox', { name: 'Ana Exemplo' })).toHaveAccessibleDescription(
    /A conversa está com você\./,
  )
  expect(within(waiting).queryByRole('checkbox')).not.toBeInTheDocument()
  expect(within(waiting).getByRole('link', { name: /José Exemplo/ })).toHaveAttribute(
    'href',
    `/clientes/${jose.contact.id}`,
  )
})

test('só envia depois de confirmar, e para quem foi escolhido', async () => {
  let started = false
  const { requests } = openApp('/clientes/antigos', {
    ...lists(() => (started ? [] : [maria])),
    'GET /api/reactivation/batches/latest': () =>
      started
        ? Response.json(
            batchOf('Sending', [{ contact: maria.contact, status: 'Waiting', reason: null }]),
          )
        : noBatch(),
    'POST /api/reactivation/batches': () => {
      started = true
      return Response.json({ id: maria.contact.id }, { status: 202 })
    },
  })
  const checkbox = await screen.findByRole('checkbox', { name: 'Maria Exemplo' })
  expect(screen.getByRole('button', { name: 'Escolha os clientes' })).toBeDisabled()

  await userEvent.click(checkbox)
  await userEvent.click(screen.getByRole('button', { name: 'Retomar 1 cliente' }))

  expect(screen.getByRole('heading', { name: 'Enviar mensagem para 1 cliente?' })).toHaveFocus()
  expect(await sentTo(requests)).toEqual([])
  // O texto aparece inteiro, com as linhas dele e sem virar parte da página.
  expect(screen.getByRole('blockquote').textContent).toBe(templateBody)
  const send = screen.getByRole('button', { name: 'Enviar' })
  act(() => {
    fireEvent.click(send)
    fireEvent.click(send)
  })

  expect(await screen.findByText(/Envio em andamento\. Mensagens enviadas: 0 de 1\./)).toBeVisible()
  expect(await sentTo(requests)).toEqual([{ contactIds: [maria.contact.id], templateBody }])
  await waitFor(() => expect(screen.getByRole('heading', { name: 'Último envio' })).toHaveFocus())
  await waitFor(() =>
    expect(screen.queryByRole('checkbox', { name: 'Maria Exemplo' })).not.toBeInTheDocument(),
  )
})

test('enquanto a mensagem não chega, não dá para conferir nem enviar', async () => {
  let release!: () => void
  const released = new Promise<void>((resolve) => (release = resolve))
  openApp('/clientes/antigos', {
    ...lists(() => [maria]),
    'GET /api/reactivation/template': async () => {
      await released
      return template()
    },
  })

  await userEvent.click(await screen.findByRole('checkbox', { name: 'Maria Exemplo' }))
  expect(screen.getByRole('button', { name: 'Carregando a mensagem…' })).toBeDisabled()
  release()

  expect(await screen.findByRole('button', { name: 'Retomar 1 cliente' })).toBeEnabled()
})

test.each([
  [
    problem(409, 'Ainda não dá para enviar.', 'Falta um modelo aprovado pelo WhatsApp.'),
    'Falta um modelo aprovado pelo WhatsApp.',
  ],
  [problem(500, 'Algo deu errado. Tente de novo.'), 'Algo deu errado. Tente de novo.'],
])('sem a mensagem, a lista abre, a tela explica e não deixa enviar', async (failure, reason) => {
  let isDown = true
  const { requests } = openApp('/clientes/antigos', {
    ...lists(() => [maria]),
    'GET /api/reactivation/template': () => (isDown ? failure.clone() : template()),
    'POST /api/reactivation/batches': () => Response.json({ id: 'lote' }, { status: 202 }),
  })
  await userEvent.click(await screen.findByRole('checkbox', { name: 'Maria Exemplo' }))
  await userEvent.click(await screen.findByRole('button', { name: 'Retomar 1 cliente' }))

  expect(screen.getByRole('alert')).toHaveTextContent(reason)
  expect(screen.getByRole('alert')).toHaveTextContent('o envio não é liberado')
  expect(screen.queryByRole('button', { name: 'Enviar' })).not.toBeInTheDocument()

  isDown = false
  await userEvent.click(screen.getByRole('button', { name: 'Tentar de novo' }))

  // O segundo toque em "Tentar de novo" pode cair em "Enviar".
  const send = await screen.findByRole('button', { name: 'Enviar' })
  expect(screen.getByRole('blockquote')).toHaveTextContent('Você ainda procura imóvel?')
  expect(screen.getByRole('heading', { name: 'Enviar mensagem para 1 cliente?' })).toHaveFocus()
  fireEvent.click(send)
  expect(await sentTo(requests)).toEqual([])

  await new Promise((resolve) => setTimeout(resolve, 850))
  await userEvent.click(send)
  await waitFor(async () => expect(await sentTo(requests)).toHaveLength(1))
})

test('se o texto mudou depois da leitura, avisa e mostra o novo', async () => {
  let body = 'Texto lido'
  const { requests } = openApp('/clientes/antigos', {
    ...lists(() => [maria]),
    'GET /api/reactivation/template': () => Response.json({ body }),
    'POST /api/reactivation/batches': () =>
      problem(409, 'O lote não começou.', 'O texto da mensagem mudou.'),
  })
  await userEvent.click(await screen.findByRole('checkbox', { name: 'Maria Exemplo' }))
  await userEvent.click(await screen.findByRole('button', { name: 'Retomar 1 cliente' }))
  body = 'Texto novo'
  // Voltar para a aba não pode trocar o texto que ele está lendo.
  act(() => void window.dispatchEvent(new Event('visibilitychange')))
  await userEvent.click(screen.getByRole('button', { name: 'Enviar' }))

  expect(await screen.findByRole('alert')).toHaveTextContent('O texto da mensagem mudou.')
  expect(await sentTo(requests)).toEqual([
    { contactIds: [maria.contact.id], templateBody: 'Texto lido' },
  ])
  await waitFor(() =>
    expect(requests.filter(({ url }) => url.endsWith('/template'))).toHaveLength(2),
  )
  await userEvent.click(screen.getByRole('button', { name: 'Retomar 1 cliente' }))
  expect(await screen.findByText('Texto novo')).toBeVisible()
})

test('voltar da confirmação não envia e mantém a escolha', async () => {
  const { requests } = openApp(
    '/clientes/antigos',
    lists(() => [maria]),
  )
  await userEvent.click(await screen.findByRole('checkbox', { name: 'Maria Exemplo' }))
  await userEvent.click(screen.getByRole('button', { name: 'Retomar 1 cliente' }))

  await userEvent.click(screen.getByRole('button', { name: 'Voltar' }))

  await waitFor(() =>
    expect(screen.getByRole('button', { name: 'Retomar 1 cliente' })).toHaveFocus(),
  )
  expect(screen.getByRole('checkbox', { name: 'Maria Exemplo' })).toBeChecked()
  expect(await sentTo(requests)).toEqual([])
})

test('se a escolhida sai da lista durante a confirmação, dá para escolher de novo', async () => {
  let items = [maria, joao]
  const { queryClient } = openApp(
    '/clientes/antigos',
    lists(() => items),
  )
  await userEvent.click(await screen.findByRole('checkbox', { name: 'Maria Exemplo' }))
  await userEvent.click(screen.getByRole('button', { name: 'Retomar 1 cliente' }))

  items = [joao]
  await act(() => queryClient.invalidateQueries({ queryKey: ['reactivation'] }))

  await waitFor(() => expect(screen.getByText('Escolha até 20 clientes por vez.')).toHaveFocus())
  await userEvent.click(screen.getByRole('checkbox', { name: 'João Exemplo' }))
  expect(screen.getByRole('button', { name: 'Retomar 1 cliente' })).toBeEnabled()
})

test('com 20 escolhidos, os outros ficam travados', async () => {
  const many = Array.from({ length: 21 }, (_, index) =>
    candidate(index + 1, `Cliente ${index + 1}`),
  )
  openApp(
    '/clientes/antigos',
    lists(() => many),
  )
  await screen.findByRole('checkbox', { name: 'Cliente 1' })

  for (const { contact } of many.slice(0, 20)) {
    await userEvent.click(screen.getByRole('checkbox', { name: contact.name! }))
  }

  expect(screen.getByRole('checkbox', { name: 'Cliente 21' })).toBeDisabled()
  expect(screen.getByRole('checkbox', { name: 'Cliente 20' })).toBeEnabled()
  expect(screen.getByRole('button', { name: 'Retomar 20 clientes (limite)' })).toBeEnabled()
}, 20_000)

test('se o lote é recusado, explica o motivo e atualiza a lista', async () => {
  let isBlocked = false
  openApp('/clientes/antigos', {
    ...lists(() => [
      isBlocked ? { ...maria, canSend: false, obstacle: 'A IA está desligada.' } : maria,
    ]),
    'POST /api/reactivation/batches': () => {
      isBlocked = true
      return Response.json(
        {
          title: 'O lote não começou, e ninguém recebeu mensagem.',
          detail: 'A IA está desligada.',
          status: 409,
        },
        { status: 409 },
      )
    },
  })
  await userEvent.click(await screen.findByRole('checkbox', { name: 'Maria Exemplo' }))
  await userEvent.click(screen.getByRole('button', { name: 'Retomar 1 cliente' }))

  await userEvent.click(screen.getByRole('button', { name: 'Enviar' }))

  const alert = await screen.findByRole('alert')
  expect(alert).toHaveTextContent('ninguém recebeu mensagem.A IA está desligada.')
  await waitFor(() =>
    expect(screen.getByRole('checkbox', { name: 'Maria Exemplo' })).toBeDisabled(),
  )
  expect(screen.getByRole('button', { name: 'Escolha os clientes' })).toBeDisabled()
})

test('mostra quem não recebeu e por quê', async () => {
  openApp('/clientes/antigos', {
    ...lists(() => []),
    'GET /api/reactivation/batches/latest': () =>
      Response.json(
        batchOf('Interrupted', [
          { contact: maria.contact, status: 'Sent', reason: null },
          { contact: joao.contact, status: 'NotSent', reason: 'Já voltou a conversar.' },
        ]),
      ),
  })

  const progress = await screen.findByRole('region', { name: 'Último envio' })

  expect(progress).toHaveTextContent('O envio parou')
  expect(progress).toHaveTextContent('Mensagens enviadas: 1 de 2.')
  expect(within(progress).getByRole('link')).toHaveTextContent('João ExemploJá voltou a conversar.')
  expect(await screen.findByText('Nenhum cliente antigo para retomar agora.')).toBeVisible()
})

test('a lista de clientes leva aos antigos', async () => {
  openApp('/clientes', {
    ...lists(() => []),
    'GET /api/contacts': () => Response.json({ items: [], nextCursor: null }),
  })

  await userEvent.click(await screen.findByRole('link', { name: 'Retomar clientes antigos' }))

  expect(await screen.findByRole('heading', { name: 'Clientes antigos' })).toBeVisible()
})
