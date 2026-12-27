import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router'
import { expect, test, vi } from 'vitest'
import { App } from '../App'

const session = {
  brokerId: '0197a1c0-0000-7000-8000-000000000001',
  name: 'Corretor Exemplo',
  csrfToken: 'codigo-de-teste',
}
const loggedOut = () =>
  Response.json({ title: 'Entre na sua conta.', status: 401 }, { status: 401 })
const loggedIn = () => Response.json(session)

type Answers = Record<string, () => Response | Promise<Response>>

function openApp(path: string, answers: Answers) {
  const requests: Request[] = []
  vi.stubGlobal('fetch', async (request: Request) => {
    requests.push(request.clone())
    const answer = answers[`${request.method} ${new URL(request.url).pathname}`]
    if (!answer) throw new Error(`Sem resposta para ${request.method} ${request.url}`)
    return answer()
  })
  render(
    <QueryClientProvider
      client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}
    >
      <MemoryRouter initialEntries={[path]}>
        <App />
      </MemoryRouter>
    </QueryClientProvider>,
  )
  return requests
}

async function fillAndSubmit() {
  await userEvent.type(await screen.findByLabelText('E-mail'), 'corretor@exemplo.test')
  await userEvent.type(screen.getByLabelText('Senha'), 'senha de exemplo')
  await userEvent.click(screen.getByRole('button', { name: 'Entrar' }))
}

test('sem login, a tela interna leva para a entrada', async () => {
  openApp('/hoje', { 'GET /api/auth/me': loggedOut })

  expect(await screen.findByLabelText('E-mail')).toBeInTheDocument()
  expect(screen.queryByRole('heading', { name: 'Hoje' })).not.toBeInTheDocument()
})

test('com e-mail e senha certos, abre a tela de hoje', async () => {
  const requests = openApp('/hoje', {
    'GET /api/auth/me': loggedOut,
    'POST /api/auth/login': loggedIn,
  })

  await fillAndSubmit()

  expect(await screen.findByRole('heading', { name: 'Hoje' })).toBeInTheDocument()
  expect(await requests.at(-1)!.json()).toEqual({
    email: 'corretor@exemplo.test',
    password: 'senha de exemplo',
  })
})

test('quem já entrou não vê a tela de entrada', async () => {
  openApp('/entrar', { 'GET /api/auth/me': loggedIn })

  expect(await screen.findByRole('heading', { name: 'Hoje' })).toBeInTheDocument()
})

test('login recusado mostra o motivo e mantém o e-mail digitado', async () => {
  openApp('/entrar', {
    'GET /api/auth/me': loggedOut,
    'POST /api/auth/login': () =>
      Response.json(
        { title: 'E-mail ou senha incorretos.', detail: 'Bloqueio por 15 minutos.' },
        { status: 401 },
      ),
  })

  await fillAndSubmit()

  expect(await screen.findByRole('alert')).toHaveTextContent(
    'E-mail ou senha incorretos.Bloqueio por 15 minutos.',
  )
  expect(screen.getByLabelText('E-mail')).toHaveValue('corretor@exemplo.test')
})

test('erro de um campo aparece junto dele', async () => {
  openApp('/entrar', {
    'GET /api/auth/me': loggedOut,
    'POST /api/auth/login': () =>
      Response.json(
        { title: 'Confira os dados enviados.', errors: { email: ['E-mail inválido.'] } },
        { status: 400 },
      ),
  })

  await fillAndSubmit()

  expect(await screen.findByText('E-mail inválido.')).toBeInTheDocument()
  expect(screen.getByLabelText('E-mail')).toHaveAccessibleDescription('E-mail inválido.')
})

test.each([
  ['sem internet', () => Promise.reject(new TypeError('Failed to fetch')), /Sem conexão/],
  ['com a API fora do ar', () => new Response('', { status: 502 }), /não respondeu/],
])('%s, a entrada explica o que houve', async (_, answer, message) => {
  openApp('/entrar', { 'GET /api/auth/me': loggedOut, 'POST /api/auth/login': answer })

  await fillAndSubmit()

  expect(await screen.findByRole('alert')).toHaveTextContent(message)
})

test('falha ao conferir a sessão permite tentar de novo', async () => {
  let online = false
  openApp('/hoje', {
    'GET /api/auth/me': () => (online ? loggedIn() : new Response('', { status: 502 })),
  })

  const retry = await screen.findByRole('button', { name: 'Tentar de novo' })
  online = true
  await userEvent.click(retry)

  expect(await screen.findByRole('heading', { name: 'Hoje' })).toBeInTheDocument()
})

test('sair envia o código de proteção e volta para a entrada', async () => {
  const requests = openApp('/hoje', {
    'GET /api/auth/me': loggedIn,
    'POST /api/auth/logout': () => new Response(null, { status: 204 }),
  })

  await userEvent.click(await screen.findByRole('button', { name: 'Sair' }))

  expect(await screen.findByLabelText('E-mail')).toBeInTheDocument()
  expect(requests.at(-1)!.headers.get('X-CSRF-Token')).toBe('codigo-de-teste')
})

test('mostrar senha revela o que foi digitado', async () => {
  openApp('/entrar', { 'GET /api/auth/me': loggedOut })
  const password = await screen.findByLabelText('Senha')

  await userEvent.click(screen.getByRole('button', { name: 'Mostrar senha' }))

  expect(password).toHaveAttribute('type', 'text')
})
