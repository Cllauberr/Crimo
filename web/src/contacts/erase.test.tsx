import { act, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import axe from 'axe-core'
import { expect, test } from 'vitest'
import { loggedIn, openApp } from '../test-app'
import type { Batch, Candidate } from '../reactivation/reactivation'
import type { Day } from '../today/day'
import type { Contact } from './contacts'

const maria: Contact = {
  id: '0197a1c0-0000-7000-8000-00000000000a',
  name: 'Maria Exemplo',
  phone: '+5588999990001',
  source: 'Indicação',
  stage: 'New',
  lostReason: null,
  consent: 'Unknown',
  lastMessageAt: null,
}

/** As horas que o React Query anota: como números, poderiam conter um trecho do telefone. */
const timestamps = ['dataUpdatedAt', 'errorUpdatedAt', 'submittedAt']

const erased = () => new Response(null, { status: 204 })

async function openContact(
  erase: () => Response | Promise<Response>,
  answers: Parameters<typeof openApp>[1] = {},
) {
  const app = openApp(`/clientes/${maria.id}`, {
    'GET /api/auth/me': loggedIn,
    [`GET /api/contacts/${maria.id}`]: () =>
      Response.json({
        contact: maria,
        conversation: { control: 'Ai', windowClosesAt: null, openHandoff: null },
        facts: [],
        nextActions: [],
      }),
    [`DELETE /api/contacts/${maria.id}`]: erase,
    'GET /api/contacts': () => Response.json({ items: [], nextCursor: null }),
    ...answers,
  })
  await userEvent.click(await screen.findByRole('button', { name: 'Excluir dados do cliente' }))
  const erasures = () => app.requests.filter((item) => item.method === 'DELETE')
  /** Tudo o que o React Query guarda, menos as horas: o que foi lido e o que foi salvo. */
  const memory = () =>
    JSON.stringify(
      [
        app.queryClient
          .getQueryCache()
          .getAll()
          .map((query) => [query.queryKey, query.state]),
        app.queryClient
          .getMutationCache()
          .getAll()
          .map((mutation) => mutation.state),
      ],
      (key, value: unknown) => (timestamps.includes(key) ? undefined : value),
    )
  return { ...app, erasures, memory }
}

async function loseContact() {
  await userEvent.selectOptions(screen.getByLabelText('Etapa do cliente'), 'Perdido')
  await userEvent.type(screen.getByLabelText('Motivo da perda'), 'Comprou com o primo')
  await userEvent.click(screen.getByRole('button', { name: 'Salvar etapa' }))
}

test('só exclui depois da confirmação, e volta para a lista com o aviso', async () => {
  const { erasures } = await openContact(erased)
  expect(screen.getByRole('heading', { name: 'Excluir os dados deste cliente?' })).toHaveFocus()
  expect(erasures()).toHaveLength(0)
  expect((await axe.run(document.querySelector('main')!)).violations).toEqual([])

  await userEvent.click(screen.getByRole('button', { name: 'Excluir de vez' }))

  const notice = await screen.findByText('Os dados do cliente foram excluídos.')
  expect(notice).toBeVisible()
  await waitFor(() => expect(notice).toHaveFocus())
  expect((await axe.run(document.querySelector('main')!)).violations).toEqual([])
  expect(screen.getByTestId('address')).toHaveTextContent(/^\/clientes$/)
  expect(erasures()).toHaveLength(1)
  expect(erasures()[0]!.headers.get('X-CSRF-Token')).toBe('codigo-de-teste')
})

test('nada do que foi lido ou salvo do cliente fica na memória', async () => {
  const { memory } = await openContact(erased, {
    [`PUT /api/contacts/${maria.id}/stage`]: () => Response.json({ ...maria, stage: 'Lost' }),
  })
  await loseContact()
  await waitFor(() => expect(memory()).toContain('"status":"success","variables":{"stage":"Lost"'))
  expect(memory()).toContain('Maria')

  await userEvent.click(screen.getByRole('button', { name: 'Excluir de vez' }))
  await screen.findByText('Os dados do cliente foram excluídos.')

  await waitFor(() => expect(memory()).not.toMatch(/Maria|99999|primo/))
  expect(memory()).not.toContain(maria.id)
})

test('Clientes, Hoje e a retomada já abertos não mostram mais o cliente, nem enquanto carregam', async () => {
  const day: Day = {
    date: '2027-03-11',
    handoffs: [],
    actions: [
      {
        contact: maria,
        action: {
          id: 'ligar',
          contactId: maria.id,
          type: 'BrokerTask',
          dueAt: '2027-03-11T12:00:00Z',
          note: null,
          status: 'Pending',
        },
        isOverdue: false,
      },
    ],
  }
  const candidate: Candidate = {
    contact: maria,
    lastTopic: null,
    canSend: false,
    obstacle: 'Falta registrar o aceite.',
  }
  const batch: Batch = {
    id: 'lote',
    status: 'Finished',
    createdAt: '2027-03-10T12:00:00Z',
    items: [{ contact: maria, status: 'NotSent', reason: 'Sem aceite.' }],
  }
  let isErased = false
  // Depois da exclusão nada responde: a tela só tem o que ficou na memória.
  const untilErased = (body: unknown) => () =>
    isErased ? new Promise<Response>(() => {}) : Response.json(body)
  const candidates = untilErased({ items: [candidate], nextCursor: null })
  await openContact(
    () => {
      isErased = true
      return erased()
    },
    {
      'GET /api/contacts': untilErased({ items: [maria], nextCursor: null }),
      'GET /api/day': untilErased(day),
      'GET /api/reactivation/batches/latest': untilErased(batch),
      'GET /api/reactivation/template': () => Response.json({ body: 'Olá!' }),
      'GET /api/reactivation/candidates': (request) =>
        request.url.includes('consent=Unknown')
          ? candidates()
          : Response.json({ items: [], nextCursor: null }),
    },
  )
  const open = (name: string) => userEvent.click(screen.getByRole('link', { name }))
  await open('Hoje')
  expect(await screen.findByRole('link', { name: /Maria Exemplo/ })).toBeVisible()
  await open('Clientes')
  expect(await screen.findByRole('link', { name: /Maria Exemplo.*99999-0001/ })).toBeVisible()
  await open('Retomar clientes antigos')
  expect(await screen.findByRole('link', { name: /Maria Exemplo.*Sem aceite/ })).toBeVisible()
  const waiting = await screen.findByRole('region', { name: 'Falta o aceite' })
  await userEvent.click(within(waiting).getByRole('link', { name: /Maria Exemplo.*99999-0001/ }))
  await userEvent.click(await screen.findByRole('button', { name: 'Excluir dados do cliente' }))

  await userEvent.click(screen.getByRole('button', { name: 'Excluir de vez' }))

  const expectOnlyLoading = () => {
    expect(document.body).not.toHaveTextContent(/Maria|99999/)
    expect(screen.getByText('Carregando…')).toBeVisible()
  }
  await screen.findByText('Os dados do cliente foram excluídos.')
  expectOnlyLoading()
  await open('Retomar clientes antigos')
  expectOnlyLoading()
  await open('Hoje')
  expectOnlyLoading()
})

test.each([
  ['dá certo', () => Response.json({ ...maria, stage: 'Lost' })],
  ['não acha mais o cliente', () => Response.json({ title: 'Não encontrado.' }, { status: 404 })],
])('salvamento que termina depois da exclusão e %s não traz os dados de volta', async (_, end) => {
  let finishSaving!: (response: Response) => void
  const { memory, requests } = await openContact(erased, {
    [`PUT /api/contacts/${maria.id}/stage`]: () =>
      new Promise<Response>((resolve) => (finishSaving = resolve)),
  })
  await loseContact()
  await userEvent.click(screen.getByRole('button', { name: 'Excluir de vez' }))
  await screen.findByText('Os dados do cliente foram excluídos.')
  await screen.findByText('Você ainda não cadastrou clientes.')
  expect(memory()).not.toMatch(/Maria|99999|primo/)
  const reads = () => requests.filter(({ url }) => new URL(url).pathname === '/api/contacts').length
  const readsBefore = reads()

  finishSaving(end())

  // Ao terminar, o salvamento pede a lista de novo.
  await waitFor(() => expect(reads()).toBeGreaterThan(readsBefore))
  await screen.findByText('Você ainda não cadastrou clientes.')
  expect(memory()).not.toMatch(/Maria|99999|primo/)
  expect(memory()).not.toContain(maria.id)
})

test('o aviso fica durante a busca e o filtro, e não volta depois de sair da lista', async () => {
  const { requests } = await openContact(erased)
  await userEvent.click(screen.getByRole('button', { name: 'Excluir de vez' }))
  const notice = await screen.findByText('Os dados do cliente foram excluídos.')

  await userEvent.selectOptions(screen.getByLabelText('Etapa'), 'Perdido')
  await userEvent.type(screen.getByRole('searchbox'), 'Bia')
  await waitFor(() => expect(requests.at(-1)!.url).toContain('search=Bia'))
  expect(notice).toBeVisible()
  expect(screen.getByRole('searchbox')).toHaveFocus()

  await userEvent.click(screen.getByRole('link', { name: 'Novo cliente' }))
  await userEvent.click(screen.getByRole('button', { name: 'Voltar do navegador' }))

  expect(await screen.findByRole('heading', { name: 'Clientes' })).toBeVisible()
  expect(screen.queryByText('Os dados do cliente foram excluídos.')).not.toBeInTheDocument()
})

test('o aviso não volta quando a lista não foi filtrada', async () => {
  await openContact(erased)
  await userEvent.click(screen.getByRole('button', { name: 'Excluir de vez' }))
  await screen.findByText('Os dados do cliente foram excluídos.')

  await userEvent.click(screen.getByRole('link', { name: 'Novo cliente' }))
  await userEvent.click(screen.getByRole('button', { name: 'Voltar do navegador' }))

  expect(await screen.findByRole('heading', { name: 'Clientes' })).toBeVisible()
  expect(screen.queryByText('Os dados do cliente foram excluídos.')).not.toBeInTheDocument()
})

test('voltar não exclui e devolve o foco', async () => {
  const { erasures } = await openContact(erased)

  await userEvent.click(screen.getByRole('button', { name: 'Voltar' }))

  expect(screen.getByRole('heading', { name: 'Exclusão de dados' })).toHaveFocus()
  expect(erasures()).toHaveLength(0)
})

test('cliente que já foi excluído em outro aparelho também sai da tela', async () => {
  await openContact(() => Response.json({ title: 'Não encontrado.' }, { status: 404 }))

  await userEvent.click(screen.getByRole('button', { name: 'Excluir de vez' }))

  expect(await screen.findByText('Os dados do cliente foram excluídos.')).toBeVisible()
})

test('se falhar, a tela diz e deixa tentar de novo', async () => {
  let isOffline = true
  const { erasures } = await openContact(() => {
    if (isOffline) throw new TypeError('Failed to fetch')
    return new Response(null, { status: 204 })
  })

  await userEvent.click(screen.getByRole('button', { name: 'Excluir de vez' }))
  const alert = await screen.findByRole('alert')
  expect(alert).toHaveTextContent('Sem conexão')
  await waitFor(() => expect(alert).toHaveFocus())

  isOffline = false
  await userEvent.click(screen.getByRole('button', { name: 'Excluir de vez' }))

  expect(await screen.findByText('Os dados do cliente foram excluídos.')).toBeVisible()
  expect(erasures()).toHaveLength(2)
})

test('dois toques no mesmo instante excluem uma vez só, também ao tentar de novo', async () => {
  let isOffline = true
  const { erasures } = await openContact(() => {
    if (isOffline) throw new TypeError('Failed to fetch')
    return erased()
  })
  const tapTwiceAtOnce = () =>
    act(() => {
      const button = screen.getByRole('button', { name: 'Excluir de vez' })
      button.click()
      button.click()
    })

  tapTwiceAtOnce()
  expect(await screen.findByRole('alert')).toHaveTextContent('Sem conexão')
  expect(erasures()).toHaveLength(1)
  isOffline = false

  tapTwiceAtOnce()
  expect(await screen.findByText('Os dados do cliente foram excluídos.')).toBeVisible()
  expect(erasures()).toHaveLength(2)
})

test('voltar logo depois de excluir não esconde a exclusão em andamento', async () => {
  let fail!: (error: Error) => void
  const { erasures } = await openContact(
    () => new Promise<Response>((_, reject) => (fail = reject)),
  )

  act(() => {
    screen.getByRole('button', { name: 'Excluir de vez' }).click()
    screen.getByRole('button', { name: 'Voltar' }).click()
  })

  expect(await screen.findByRole('button', { name: 'Excluindo…' })).toBeDisabled()
  expect(screen.getByRole('button', { name: 'Voltar' })).toBeDisabled()
  await waitFor(() => expect(erasures()).toHaveLength(1))
  fail(new TypeError('Failed to fetch'))
  expect(await screen.findByRole('alert')).toHaveTextContent('Sem conexão')

  await userEvent.click(screen.getByRole('button', { name: 'Voltar' }))

  expect(screen.getByRole('button', { name: 'Excluir dados do cliente' })).toBeVisible()
})
