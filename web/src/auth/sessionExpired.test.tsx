import { act, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, test } from 'vitest'
import { loggedIn, loggedOut, openApp } from '../test-app'

const notice = 'Sua sessão terminou. Entre de novo para continuar.'
const emptyDay = () => Response.json({ date: '2027-03-11', handoffs: [], actions: [] })
const wrongPassword = () =>
  Response.json({ title: 'E-mail ou senha incorretos.', status: 401 }, { status: 401 })

async function fillAndSubmit() {
  await userEvent.type(await screen.findByLabelText('E-mail'), 'corretor@exemplo.test')
  await userEvent.type(screen.getByLabelText('Senha'), 'senha de exemplo')
  await userEvent.click(screen.getByRole('button', { name: 'Entrar' }))
}

/** Abre a tela de hoje com a sessão boa. Depois de `expire`, a API recusa todos os pedidos. */
async function openWithSession(answers: Parameters<typeof openApp>[1] = {}) {
  let isOpen = true
  const app = openApp('/hoje?filtro=novos', {
    'GET /api/auth/me': () => (isOpen ? loggedIn() : loggedOut()),
    'GET /api/day': () => (isOpen ? emptyDay() : loggedOut()),
    'GET /api/settings/ai': () => (isOpen ? Response.json({ isEnabled: true }) : loggedOut()),
    'POST /api/auth/login': () => {
      isOpen = true
      return loggedIn()
    },
    ...answers,
  })
  await screen.findByText('Nada atrasado e nada para hoje.')
  return { ...app, expire: () => (isOpen = false) }
}

test('sessão que cai em vários pedidos juntos gera um aviso só e apaga os dados', async () => {
  const { queryClient, requests, expire } = await openWithSession()
  queryClient.setQueryData(['clientes'], ['Cliente Exemplo'])
  const before = requests.length
  expire()

  await act(() => queryClient.refetchQueries({ type: 'active', predicate: isNotSession }))

  // Um aviso com papel de alerta é lido pelo leitor de tela assim que aparece.
  expect(await screen.findByText(notice)).toHaveAttribute('role', 'alert')
  expect(screen.getAllByRole('alert')).toHaveLength(1)
  expect(requests.length - before).toBeGreaterThan(1)
  expect(screen.queryByRole('heading', { name: 'Hoje' })).not.toBeInTheDocument()
  await waitFor(() =>
    expect(queryClient.getQueryCache().getAll().filter(isNotSession)).toHaveLength(0),
  )
  expect(queryClient.getMutationCache().getAll()).toEqual([])
})

test('depois de entrar, volta à tela em que estava, e sair não repete o aviso', async () => {
  const { queryClient, expire } = await openWithSession({
    'POST /api/auth/logout': () => new Response(null, { status: 204 }),
  })
  expire()
  await act(() => queryClient.refetchQueries({ queryKey: ['day'] }))
  await screen.findByText(notice)

  await fillAndSubmit()

  await screen.findByRole('heading', { name: 'Hoje' })
  expect(screen.getByTestId('address')).toHaveTextContent('/hoje?filtro=novos')
  expect(screen.queryByText(notice)).not.toBeInTheDocument()

  await userEvent.click(screen.getByRole('button', { name: 'Sair' }))

  await screen.findByLabelText('E-mail')
  expect(screen.queryByText(notice)).not.toBeInTheDocument()
})

test('a senha errada troca o aviso pelo motivo da recusa', async () => {
  const { queryClient, expire } = await openWithSession({ 'POST /api/auth/login': wrongPassword })
  expire()
  await act(() => queryClient.refetchQueries({ queryKey: ['day'] }))
  await screen.findByText(notice)

  await fillAndSubmit()

  expect(await screen.findByText('E-mail ou senha incorretos.')).toBeInTheDocument()
  expect(screen.queryByText(notice)).not.toBeInTheDocument()
})

test('na primeira visita não há aviso, nem depois de errar a senha', async () => {
  const { queryClient } = openApp('/hoje', {
    'GET /api/auth/me': loggedOut,
    'POST /api/auth/login': wrongPassword,
  })
  await screen.findByLabelText('E-mail')
  expect(screen.queryByRole('alert')).not.toBeInTheDocument()

  await fillAndSubmit()

  expect(await screen.findByRole('alert')).toHaveTextContent('E-mail ou senha incorretos.')
  expect(screen.queryByText(notice)).not.toBeInTheDocument()
  // Nem fica guardado para aparecer depois.
  expect(queryClient.getQueryData(['session', 'expired'])).toBeFalsy()
})

test('sair não mostra o aviso, mesmo se outro pedido for recusado antes da resposta', async () => {
  let confirmLogout: (response: Response) => void = () => {}
  const { queryClient, expire } = await openWithSession({
    'POST /api/auth/logout': () => new Promise<Response>((resolve) => (confirmLogout = resolve)),
  })
  await userEvent.click(screen.getByRole('button', { name: 'Sair' }))
  expire()
  await act(() => queryClient.refetchQueries({ queryKey: ['day'] }))
  await screen.findByLabelText('E-mail')

  confirmLogout(new Response(null, { status: 204 }))

  await waitFor(() => expect(screen.queryByText(notice)).not.toBeInTheDocument())
})

test.each([
  ['falha de rede', () => Promise.reject(new TypeError('Failed to fetch')), /Sem conexão/],
  ['503', () => new Response('', { status: 503 }), /não respondeu/],
])('%s não é sessão encerrada', async (_, failure, message) => {
  let fails = false
  const { queryClient } = await openWithSession({
    'GET /api/day': () => (fails ? failure() : emptyDay()),
  })
  fails = true

  await act(() => queryClient.refetchQueries({ queryKey: ['day'] }))

  expect(await screen.findByText(message)).toBeInTheDocument()
  expect(screen.getByRole('heading', { name: 'Hoje' })).toBeInTheDocument()
  expect(screen.queryByText(notice)).not.toBeInTheDocument()
})

function isNotSession({ queryKey }: { queryKey: readonly unknown[] }) {
  return queryKey[0] !== 'session'
}
