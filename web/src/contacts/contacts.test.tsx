import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, test } from 'vitest'
import { loggedIn, loggedOut, openApp } from '../test-app'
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
const joao: Contact = {
  ...maria,
  id: '0197a1c0-0000-7000-8000-00000000000b',
  name: 'João Exemplo',
  phone: '+5588999990002',
  stage: 'Visit',
}
const page = (items: Contact[], nextCursor: string | null = null) =>
  Response.json({ items, nextCursor })
const detail = (contact: Contact) =>
  Response.json({
    contact,
    conversation: { control: 'Ai', windowClosesAt: null, openHandoff: null },
    facts: [],
    nextActions: [],
  })
const phoneInUse = () =>
  Response.json(
    { title: 'Este telefone já está cadastrado.', status: 409, contactId: maria.id },
    { status: 409 },
  )
const session = { 'GET /api/auth/me': loggedIn }
const queryOf = (request: Request) => new URL(request.url).search

test('a lista mostra nome, telefone e etapa', async () => {
  openApp('/clientes', { ...session, 'GET /api/contacts': () => page([maria, joao]) })

  const item = await screen.findByRole('link', { name: /João Exemplo/ })

  expect(item).toHaveTextContent('(88) 99999-0002')
  expect(item).toHaveTextContent('Visita')
  expect(screen.queryByRole('button', { name: 'Mostrar mais' })).not.toBeInTheDocument()
})

test('sem clientes, a lista diz que ainda não há cadastro', async () => {
  openApp('/clientes', { ...session, 'GET /api/contacts': () => page([]) })

  expect(await screen.findByText('Você ainda não cadastrou clientes.')).toBeInTheDocument()
})

test('busca e etapa trocadas em seguida valem juntas e ficam no endereço', async () => {
  const { requests } = openApp('/clientes', {
    ...session,
    'GET /api/contacts': (request) => page(queryOf(request) ? [joao] : [maria, joao]),
  })
  await screen.findByRole('link', { name: /Maria/ })

  await userEvent.type(screen.getByRole('searchbox'), 'joão')
  await userEvent.selectOptions(screen.getByRole('combobox', { name: 'Etapa' }), 'Visita')

  await waitFor(() => {
    const query = new URLSearchParams(queryOf(requests.at(-1)!))
    expect(Object.fromEntries(query)).toEqual({ search: 'joão', stage: 'Visit' })
  })
  await waitFor(() => expect(screen.queryByRole('link', { name: /Maria/ })).toBeNull())
  const address = new URLSearchParams(screen.getByTestId('address').textContent.split('?')[1])
  expect(Object.fromEntries(address)).toEqual({ busca: 'joão', etapa: 'Visit' })
})

test('tocar em Clientes na barra limpa a busca', async () => {
  openApp('/clientes?busca=maria', { ...session, 'GET /api/contacts': () => page([maria]) })
  expect(await screen.findByRole('searchbox')).toHaveValue('maria')

  await userEvent.click(screen.getByRole('link', { name: 'Clientes' }))

  expect(screen.getByRole('searchbox')).toHaveValue('')
  expect(screen.getByTestId('address')).toHaveTextContent(/^\/clientes$/)
})

test('espaço digitado no fim da busca não some do campo', async () => {
  openApp('/clientes', { ...session, 'GET /api/contacts': () => page([maria]) })
  const search = await screen.findByRole('searchbox')

  await userEvent.type(search, 'maria ')
  await waitFor(() => expect(screen.getByTestId('address')).toHaveTextContent('?busca=maria'))

  expect(search).toHaveValue('maria ')
})

test('voltar no navegador recupera a busca e a mantém', async () => {
  openApp('/clientes', { ...session, 'GET /api/contacts': () => page([maria]) })
  const search = await screen.findByRole('searchbox')
  await userEvent.type(search, 'maria')
  await waitFor(() => expect(screen.getByTestId('address')).toHaveTextContent('?busca=maria'))
  await userEvent.click(screen.getByRole('link', { name: 'Clientes' }))
  expect(search).toHaveValue('')

  await userEvent.click(screen.getByRole('button', { name: 'Voltar do navegador' }))
  await new Promise((resolve) => setTimeout(resolve, 400))

  expect(search).toHaveValue('maria')
  expect(screen.getByTestId('address')).toHaveTextContent('/clientes?busca=maria')
})

test('mostrar mais acrescenta a página seguinte', async () => {
  openApp('/clientes', {
    ...session,
    'GET /api/contacts': (request) =>
      queryOf(request).includes('cursor=proxima') ? page([joao]) : page([maria], 'proxima'),
  })

  await userEvent.click(await screen.findByRole('button', { name: 'Mostrar mais' }))

  expect(await screen.findByRole('link', { name: /João/ })).toBeInTheDocument()
  expect(screen.getByRole('link', { name: /Maria/ })).toBeInTheDocument()
  expect(screen.queryByRole('button', { name: 'Mostrar mais' })).not.toBeInTheDocument()
})

test('nome e telefone bastam para cadastrar', async () => {
  const { requests } = openApp('/clientes/novo', {
    ...session,
    'POST /api/contacts': () => Response.json(maria, { status: 201 }),
    'GET /api/contacts': () => page([maria]),
  })

  await userEvent.type(await screen.findByLabelText('Nome'), 'Maria Exemplo')
  await userEvent.type(screen.getByLabelText('Telefone'), '88 99999-0001')
  await userEvent.click(screen.getByRole('button', { name: 'Salvar' }))

  expect(await screen.findByRole('link', { name: /Maria Exemplo/ })).toBeInTheDocument()
  const post = requests.find((request) => request.method === 'POST')!
  expect(await post.json()).toEqual({ name: 'Maria Exemplo', phone: '88 99999-0001' })
})

test('telefone recusado aparece junto do campo e mantém o que foi digitado', async () => {
  openApp('/clientes/novo', {
    ...session,
    'POST /api/contacts': () =>
      Response.json(
        { title: 'Confira os dados enviados.', errors: { phone: ['Informe o telefone com DDD.'] } },
        { status: 400 },
      ),
  })

  await userEvent.type(await screen.findByLabelText('Nome'), 'Maria Exemplo')
  await userEvent.type(screen.getByLabelText('Telefone'), '123')
  await userEvent.click(screen.getByRole('button', { name: 'Salvar' }))

  await waitFor(() =>
    expect(screen.getByLabelText('Telefone')).toHaveAccessibleDescription(
      'Informe o telefone com DDD.',
    ),
  )
  expect(screen.getByLabelText('Nome')).toHaveValue('Maria Exemplo')
})

test('telefone já cadastrado abre o cadastro atual', async () => {
  openApp('/clientes/novo', {
    ...session,
    'POST /api/contacts': phoneInUse,
    [`GET /api/contacts/${maria.id}`]: () => detail(maria),
  })

  await userEvent.type(await screen.findByLabelText('Nome'), 'Outra Maria')
  await userEvent.type(screen.getByLabelText('Telefone'), '88 99999-0001')
  await userEvent.click(screen.getByRole('button', { name: 'Salvar' }))

  expect(await screen.findByRole('heading', { name: 'Maria Exemplo' })).toBeInTheDocument()
  expect(screen.getByRole('status')).toHaveTextContent('já estava cadastrado')
})

test('editar envia só o que mudou, e reabrir mostra o cadastro novo', async () => {
  let saved = maria
  const { requests } = openApp(`/clientes/${maria.id}/editar`, {
    ...session,
    [`GET /api/contacts/${maria.id}`]: () => detail(saved),
    [`PATCH /api/contacts/${maria.id}`]: () => {
      saved = { ...maria, name: 'Maria Silva Exemplo' }
      return Response.json(saved)
    },
    'GET /api/contacts': () => page([saved]),
  })
  const name = await screen.findByLabelText('Nome')
  expect(screen.getByLabelText('Telefone')).toHaveValue('(88) 99999-0001')

  await userEvent.clear(name)
  await userEvent.type(name, 'Maria Silva Exemplo')
  await userEvent.click(screen.getByRole('button', { name: 'Salvar' }))
  expect(await screen.findByRole('heading', { name: 'Maria Silva Exemplo' })).toBeInTheDocument()
  await userEvent.click(screen.getByRole('link', { name: 'Editar' }))

  expect(await screen.findByLabelText('Nome')).toHaveValue('Maria Silva Exemplo')
  const patch = requests.find((request) => request.method === 'PATCH')!
  expect(await patch.json()).toEqual({ name: 'Maria Silva Exemplo' })
})

test('editar para o telefone de outro cliente oferece abrir o outro', async () => {
  openApp(`/clientes/${joao.id}/editar`, {
    ...session,
    [`GET /api/contacts/${joao.id}`]: () => detail(joao),
    [`PATCH /api/contacts/${joao.id}`]: phoneInUse,
    [`GET /api/contacts/${maria.id}`]: () => detail(maria),
  })
  const phone = await screen.findByLabelText('Telefone')

  await userEvent.clear(phone)
  await userEvent.type(phone, '88 99999-0001')
  await userEvent.click(screen.getByRole('button', { name: 'Salvar' }))
  const alert = await screen.findByRole('alert')
  await userEvent.click(within(alert).getByRole('link', { name: 'Abrir esse cadastro' }))

  expect(await screen.findByRole('heading', { name: 'Maria Exemplo' })).toBeInTheDocument()
  expect(screen.queryByRole('alert')).not.toBeInTheDocument()
})

test('sessão encerrada no meio do uso volta para a entrada sem deixar dados', async () => {
  let expired = false
  const { queryClient } = openApp('/clientes', {
    ...session,
    'GET /api/contacts': () => (expired ? loggedOut() : page([maria])),
  })
  await screen.findByRole('link', { name: /Maria/ })
  expired = true

  await userEvent.selectOptions(screen.getByRole('combobox', { name: 'Etapa' }), 'Visita')

  expect(await screen.findByLabelText('E-mail')).toBeInTheDocument()
  expect(queryClient.getQueriesData({ queryKey: ['contacts'] })).toEqual([])
})

test('falha ao carregar a lista permite tentar de novo', async () => {
  let online = false
  openApp('/clientes', {
    ...session,
    'GET /api/contacts': () => (online ? page([maria]) : new Response('', { status: 502 })),
  })
  const retry = await screen.findByRole('button', { name: 'Tentar de novo' })
  online = true

  await userEvent.click(retry)

  expect(await screen.findByRole('link', { name: /Maria/ })).toBeInTheDocument()
})

test('durante o envio, o botão Salvar não aceita outro toque', async () => {
  let answer: (response: Response) => void = () => {}
  const { requests } = openApp('/clientes/novo', {
    ...session,
    'POST /api/contacts': () => new Promise<Response>((resolve) => (answer = resolve)),
    'GET /api/contacts': () => page([maria]),
  })
  await userEvent.type(await screen.findByLabelText('Nome'), 'Maria Exemplo')
  await userEvent.type(screen.getByLabelText('Telefone'), '88 99999-0001')

  await userEvent.dblClick(screen.getByRole('button', { name: 'Salvar' }))

  expect(await screen.findByRole('button', { name: 'Salvando…' })).toBeDisabled()
  answer(Response.json(maria, { status: 201 }))
  await screen.findByRole('link', { name: /Maria Exemplo/ })
  expect(requests.filter((request) => request.method === 'POST')).toHaveLength(1)
})

test('sessão encerrada ao salvar volta para a entrada', async () => {
  openApp('/clientes/novo', { ...session, 'POST /api/contacts': loggedOut })
  await userEvent.type(await screen.findByLabelText('Nome'), 'Maria Exemplo')
  await userEvent.type(screen.getByLabelText('Telefone'), '88 99999-0001')

  await userEvent.click(screen.getByRole('button', { name: 'Salvar' }))

  expect(await screen.findByLabelText('E-mail')).toBeInTheDocument()
})

test('editar só a origem não reenvia nome nem telefone', async () => {
  const { requests } = openApp(`/clientes/${maria.id}/editar`, {
    ...session,
    [`GET /api/contacts/${maria.id}`]: () => detail(maria),
    [`PATCH /api/contacts/${maria.id}`]: () => Response.json(maria),
    'GET /api/contacts': () => page([maria]),
  })
  const source = await screen.findByLabelText('Origem')

  await userEvent.clear(source)
  await userEvent.type(source, 'Instagram')
  await userEvent.click(screen.getByRole('button', { name: 'Salvar' }))

  await screen.findByRole('heading', { name: 'Maria Exemplo' })
  const patch = requests.find((request) => request.method === 'PATCH')!
  expect(await patch.json()).toEqual({ source: 'Instagram' })
})

test('cliente que não mostra o número pode ser editado sem informar telefone', async () => {
  const semNumero: Contact = { ...maria, phone: null }
  const { requests } = openApp(`/clientes/${maria.id}`, {
    ...session,
    [`GET /api/contacts/${maria.id}`]: () => detail(semNumero),
    [`PATCH /api/contacts/${maria.id}`]: () => Response.json(semNumero),
  })
  expect(await screen.findByText('Sem telefone')).not.toHaveAttribute('href')
  await userEvent.click(screen.getByRole('link', { name: 'Editar' }))
  expect(await screen.findByLabelText('Telefone')).toHaveValue('')
  expect(screen.getByLabelText('Telefone')).not.toBeRequired()
  await userEvent.type(screen.getByLabelText('Nome'), ' Silva')

  await userEvent.click(screen.getByRole('button', { name: 'Salvar' }))

  expect(await screen.findByRole('link', { name: 'Editar' })).toBeInTheDocument()
  const sent = requests.find((request) => request.method === 'PATCH')!
  expect(await sent.json()).toEqual({ name: 'Maria Exemplo Silva' })
})
