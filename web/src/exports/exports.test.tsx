import { fireEvent, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import axe from 'axe-core'
import { afterEach, beforeEach, expect, test, vi } from 'vitest'
import { loggedIn, loggedOut, openApp } from '../test-app'
import { releaseDelay } from './exports'

const text = '\uFEFF"Nome";"Telefone"\r\n"Maria Exemplo";"(88) 99999-0001"\r\n'
const csv = () => new Response(text, { headers: { 'Content-Type': 'text/csv; charset=utf-8' } })

/** Os arquivos que o navegador salvaria, e os que ainda ocupam a memória. */
let saved: { name: string; content: Blob }[]
let inMemory: Map<string, Blob>

beforeEach(() => {
  saved = []
  inMemory = new Map()
  let count = 0
  vi.stubGlobal(
    'URL',
    class extends URL {
      static override createObjectURL(content: Blob) {
        const address = `blob:arquivo-${++count}`
        inMemory.set(address, content)
        return address
      }
      static override revokeObjectURL(address: string) {
        inMemory.delete(address)
      }
    },
  )
  vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (
    this: HTMLAnchorElement,
  ) {
    saved.push({ name: this.download, content: inMemory.get(this.href)! })
  })
})

afterEach(() => {
  vi.useRealTimers()
  vi.restoreAllMocks()
})

async function openExports(answers: Parameters<typeof openApp>[1]) {
  const app = openApp('/clientes/baixar', {
    'GET /api/auth/me': loggedIn,
    'GET /api/contacts': () => Response.json({ items: [], nextCursor: null }),
    ...answers,
  })
  await screen.findByRole('heading', { name: 'Baixar dados' })
  const downloads = () => app.requests.filter(({ url }) => url.includes('/api/exports/'))
  return { ...app, downloads }
}

/** Uma resposta que só chega quando o teste manda. */
function waitingAnswer() {
  let finish!: (response: Response) => void
  const answer = new Promise<Response>((resolve) => (finish = resolve))
  return { answer: () => answer, finish }
}

const button = (name: string) => screen.getByRole('button', { name })

test('a lista de clientes leva para a tela, que avisa dos dados pessoais', async () => {
  openApp('/clientes', {
    'GET /api/auth/me': loggedIn,
    'GET /api/contacts': () => Response.json({ items: [], nextCursor: null }),
  })

  await userEvent.click(await screen.findByRole('link', { name: 'Baixar dados' }))

  expect(screen.getByText(/dados pessoais dos seus clientes/)).toBeVisible()
  expect((await axe.run(document.querySelector('main')!)).violations).toEqual([])
})

test.each([
  ['Baixar clientes', '/api/exports/contacts', 'clientes.csv'],
  ['Baixar histórico', '/api/exports/history', 'historico.csv'],
])('%s salva o arquivo igual ao que a API enviou', async (name, path, fileName) => {
  const { downloads } = await openExports({ [`GET ${path}`]: csv })

  await userEvent.click(button(name))

  expect(await screen.findByText(/Arquivo pronto/)).toBeVisible()
  expect(downloads()).toHaveLength(1)
  expect(saved.map((file) => file.name)).toEqual([fileName])
  // Em bytes, porque ler como texto esconderia a falta da marca que o Excel usa para os acentos.
  const bytes = new Uint8Array(await saved[0]!.content.arrayBuffer())
  expect([...bytes]).toEqual([...new TextEncoder().encode(text)])
  expect(button(name)).toHaveFocus()
})

test('durante o download, avisa e não começa outro', async () => {
  const { answer, finish } = waitingAnswer()
  const { downloads } = await openExports({
    'GET /api/exports/history': answer,
    'GET /api/exports/contacts': csv,
  })

  // Dois toques seguidos, sem dar tempo de a tela mudar.
  fireEvent.click(button('Baixar histórico'))
  fireEvent.click(button('Baixar histórico'))
  expect(await screen.findByText(/Baixando…/)).toHaveAttribute('role', 'status')
  await userEvent.click(button('Baixar histórico'))
  await userEvent.click(button('Baixar clientes'))

  expect(button('Baixar histórico')).toHaveAttribute('aria-disabled', 'true')
  expect(button('Baixar clientes')).toHaveAttribute('aria-disabled', 'true')
  expect(downloads()).toHaveLength(1)
  expect((await axe.run(document.querySelector('main')!)).violations).toEqual([])

  finish(csv())
  await screen.findByText(/Arquivo pronto/)
  expect(saved).toHaveLength(1)

  await userEvent.click(button('Baixar clientes'))
  await waitFor(() => expect(saved.map((file) => file.name)).toContain('clientes.csv'))
})

test('arquivo cortado no meio não é salvo, e dá para tentar de novo', async () => {
  let isBroken = true
  const cut = () => {
    let sentStart = false
    return new Response(
      new ReadableStream({
        pull(stream) {
          if (sentStart) return stream.error(new TypeError('network error'))
          sentStart = true
          stream.enqueue(new TextEncoder().encode(text))
        },
      }),
    )
  }
  await openExports({ 'GET /api/exports/history': () => (isBroken ? cut() : csv()) })

  await userEvent.click(button('Baixar histórico'))

  expect(await screen.findByRole('alert')).toHaveTextContent('não chegou inteiro e não foi salvo')
  expect(screen.queryByText(/Arquivo pronto/)).not.toBeInTheDocument()
  expect(saved).toEqual([])
  expect(inMemory.size).toBe(0)

  isBroken = false
  await userEvent.click(button('Baixar histórico'))

  expect(await screen.findByText(/Arquivo pronto/)).toBeVisible()
  expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  expect(saved).toHaveLength(1)
})

test.each([
  [
    'sem conexão',
    () => {
      throw new TypeError('Failed to fetch')
    },
    'Sem conexão',
  ],
  [
    'com erro da API',
    () => Response.json({ title: 'Algo deu errado.', status: 500 }, { status: 500 }),
    'Algo deu errado.',
  ],
])('%s, mostra o erro e não salva nada', async (_, answer, message) => {
  await openExports({ 'GET /api/exports/contacts': answer })

  await userEvent.click(button('Baixar clientes'))

  expect(await screen.findByRole('alert')).toHaveTextContent(message)
  expect(button('Baixar clientes')).toHaveAttribute('aria-disabled', 'false')
  expect(saved).toEqual([])
})

test('com a sessão expirada, volta para a entrada', async () => {
  await openExports({ 'GET /api/exports/contacts': loggedOut })

  await userEvent.click(button('Baixar clientes'))

  expect(await screen.findByRole('button', { name: 'Entrar' })).toBeVisible()
  expect(saved).toEqual([])
})

test.each([
  ['a sessão acabou', loggedOut, () => screen.findByRole('button', { name: 'Entrar' })],
  [
    'não dá para conferir a sessão',
    () => {
      throw new TypeError('Failed to fetch')
    },
    () => screen.findByText(/Sem conexão/),
  ],
])('se %s durante o download, nada é salvo', async (_, checkSession, findResult) => {
  const { answer, finish } = waitingAnswer()
  let isDownloading = false
  await openExports({
    'GET /api/auth/me': () => (isDownloading ? checkSession() : loggedIn()),
    'GET /api/exports/history': answer,
  })
  await userEvent.click(button('Baixar histórico'))
  await screen.findByText(/Baixando…/)

  isDownloading = true
  finish(csv())

  expect(await findResult()).toBeVisible()
  expect(saved).toEqual([])
  expect(inMemory.size).toBe(0)
})

test('sair da tela cancela o download', async () => {
  const { answer, finish } = waitingAnswer()
  let signal!: AbortSignal
  await openExports({
    'GET /api/exports/history': (request) => {
      signal = request.signal
      return answer()
    },
  })
  await userEvent.click(button('Baixar histórico'))
  expect(signal.aborted).toBe(false)

  await userEvent.click(screen.getByRole('link', { name: 'Voltar para clientes' }))
  await screen.findByRole('heading', { name: 'Clientes' })
  expect(signal.aborted).toBe(true)

  const response = csv()
  finish(response)
  await waitFor(() => expect(response.bodyUsed).toBe(true))
  await new Promise((resolve) => setTimeout(resolve, 50))
  expect(saved).toEqual([])
})

test('o conteúdo não fica na memória depois de salvo', async () => {
  vi.useFakeTimers({ shouldAdvanceTime: true })
  const { queryClient } = await openExports({ 'GET /api/exports/contacts': csv })

  fireEvent.click(button('Baixar clientes'))
  await screen.findByText(/Arquivo pronto/)

  const mutations = queryClient.getMutationCache().getAll()
  expect(mutations.map((mutation) => mutation.state.data)).toEqual([undefined])
  expect(inMemory.size).toBe(1)

  vi.advanceTimersByTime(releaseDelay)

  expect(inMemory.size).toBe(0)
})
