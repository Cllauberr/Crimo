import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, test } from 'vitest'
import { loggedIn, loggedOut, openApp, session } from '../test-app'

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
  const { requests } = openApp('/hoje', {
    'GET /api/auth/me': loggedOut,
    'POST /api/auth/login': loggedIn,
  })

  await fillAndSubmit()

  expect(await screen.findByRole('heading', { name: 'Hoje' })).toBeInTheDocument()
  const login = requests.find((request) => request.url.endsWith('/login'))!
  expect(await login.json()).toEqual({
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
  ['com resposta que não é da API', () => new Response('<html>'), /não respondeu/],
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
  const { requests } = openApp('/hoje', {
    'GET /api/auth/me': loggedIn,
    'POST /api/auth/logout': () => new Response(null, { status: 204 }),
  })

  await userEvent.click(await screen.findByRole('button', { name: 'Sair' }))

  expect(await screen.findByLabelText('E-mail')).toBeInTheDocument()
  // O último pedido é o de sair: depois dele, a tela que fechou não pede mais nada.
  expect(requests.at(-1)!.url).toMatch(/logout$/)
  expect(requests.at(-1)!.headers.get('X-CSRF-Token')).toBe('codigo-de-teste')
})

test('mostrar senha revela o que foi digitado', async () => {
  openApp('/entrar', { 'GET /api/auth/me': loggedOut })
  const password = await screen.findByLabelText('Senha')

  await userEvent.click(screen.getByRole('button', { name: 'Mostrar senha' }))

  expect(password).toHaveAttribute('type', 'text')
})

test('com o celular offline, entrar avisa em vez de ficar esperando', async () => {
  openApp('/entrar', {
    'GET /api/auth/me': loggedOut,
    'POST /api/auth/login': () => Promise.reject(new TypeError('Failed to fetch')),
  })
  await screen.findByLabelText('E-mail')
  window.dispatchEvent(new Event('offline'))

  await fillAndSubmit()

  expect(await screen.findByRole('alert')).toHaveTextContent(/Sem conexão/)
  expect(screen.getByRole('button', { name: 'Entrar' })).toBeEnabled()
})

test('com o celular offline, sair avisa que a sessão continua aberta', async () => {
  openApp('/hoje', {
    'GET /api/auth/me': loggedIn,
    'POST /api/auth/logout': () => Promise.reject(new TypeError('Failed to fetch')),
  })
  const logout = await screen.findByRole('button', { name: 'Sair' })
  window.dispatchEvent(new Event('offline'))

  await userEvent.click(logout)

  expect(await screen.findByRole('alert')).toHaveTextContent(/Sem conexão/)
  expect(screen.getByRole('heading', { name: 'Hoje' })).toBeInTheDocument()
})

test('resposta atrasada da conferência não tira quem acabou de entrar', async () => {
  let answerLate: (response: Response) => void = () => {}
  openApp('/entrar', {
    'GET /api/auth/me': () => new Promise<Response>((resolve) => (answerLate = resolve)),
    'POST /api/auth/login': loggedIn,
  })
  await fillAndSubmit()
  await screen.findByRole('heading', { name: 'Hoje' })

  answerLate(loggedOut())
  await new Promise((resolve) => setTimeout(resolve, 50))

  expect(screen.getByRole('heading', { name: 'Hoje' })).toBeInTheDocument()
})

test('depois de entrar, volta ao endereço pedido', async () => {
  openApp('/hoje?filtro=novos', {
    'GET /api/auth/me': loggedOut,
    'POST /api/auth/login': loggedIn,
  })

  await fillAndSubmit()

  await screen.findByRole('heading', { name: 'Hoje' })
  expect(screen.getByTestId('address')).toHaveTextContent('/hoje?filtro=novos')
})

test('sair usa o código recebido no login e apaga os dados da memória', async () => {
  const { requests, queryClient } = openApp('/entrar', {
    'GET /api/auth/me': loggedOut,
    'POST /api/auth/login': () => Response.json({ ...session, csrfToken: 'codigo-do-login' }),
    'POST /api/auth/logout': () => new Response(null, { status: 204 }),
  })
  await fillAndSubmit()
  const logout = await screen.findByRole('button', { name: 'Sair' })
  // Nem a senha digitada fica guardada depois de entrar.
  await waitFor(() => expect(queryClient.getMutationCache().getAll()).toEqual([]))
  queryClient.setQueryData(['clientes'], ['Cliente Exemplo'])

  await userEvent.click(logout)

  await screen.findByLabelText('E-mail')
  // O último pedido é o de sair: depois dele, a tela que fechou não pede mais nada.
  expect(requests.at(-1)!.url).toMatch(/logout$/)
  expect(requests.at(-1)!.headers.get('X-CSRF-Token')).toBe('codigo-do-login')
  expect(queryClient.getQueryData(['clientes'])).toBeUndefined()
  expect(queryClient.getMutationCache().getAll()).toEqual([])
})

test('sair com a sessão já encerrada volta para a entrada', async () => {
  openApp('/hoje', { 'GET /api/auth/me': loggedIn, 'POST /api/auth/logout': loggedOut })

  await userEvent.click(await screen.findByRole('button', { name: 'Sair' }))

  expect(await screen.findByLabelText('E-mail')).toBeInTheDocument()
})
