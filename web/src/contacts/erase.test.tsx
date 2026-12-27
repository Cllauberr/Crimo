import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import axe from 'axe-core'
import { expect, test } from 'vitest'
import { loggedIn, openApp } from '../test-app'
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

async function openContact(erase: () => Response | Promise<Response>) {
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
  })
  await userEvent.click(await screen.findByRole('button', { name: 'Excluir dados do cliente' }))
  const erasures = () => app.requests.filter((item) => item.method === 'DELETE')
  return { ...app, erasures }
}

test('só exclui depois da confirmação, e volta para a lista com o aviso', async () => {
  const { erasures, queryClient } = await openContact(() => new Response(null, { status: 204 }))
  expect(screen.getByRole('heading', { name: 'Excluir os dados deste cliente?' })).toHaveFocus()
  expect(erasures()).toHaveLength(0)
  expect((await axe.run(document.querySelector('main')!)).violations).toEqual([])

  await userEvent.click(screen.getByRole('button', { name: 'Excluir de vez' }))

  expect(await screen.findByText('Os dados do cliente foram excluídos.')).toBeVisible()
  expect(screen.getByTestId('address')).toHaveTextContent(/^\/clientes$/)
  expect(erasures()).toHaveLength(1)
  expect(erasures()[0]!.headers.get('X-CSRF-Token')).toBe('codigo-de-teste')
  // Nada do cliente fica guardado na memória do aparelho.
  await waitFor(() =>
    expect(
      JSON.stringify(
        queryClient
          .getQueryCache()
          .getAll()
          .map((query) => query.state.data),
      ),
    ).not.toContain('Maria'),
  )
})

test('voltar não exclui e devolve o foco', async () => {
  const { erasures } = await openContact(() => new Response(null, { status: 204 }))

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
  expect(alert).toHaveFocus()

  isOffline = false
  await userEvent.click(screen.getByRole('button', { name: 'Excluir de vez' }))

  expect(await screen.findByText('Os dados do cliente foram excluídos.')).toBeVisible()
  expect(erasures()).toHaveLength(2)
})
