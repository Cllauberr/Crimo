import { act, fireEvent, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import axe from 'axe-core'
import { expect, test } from 'vitest'
import type { components } from '../api/schema'
import { loggedIn, loggedOut, openApp } from '../test-app'

type Sent = components['schemas']['ContactImport']

const route = 'POST /api/contacts/import'
const answer = (created: number, alreadyExisting = 0, invalid: string[] = []) =>
  Response.json({ created, alreadyExisting, invalid })

async function openImport(send: (request: Request) => Response | Promise<Response>) {
  const app = openApp('/clientes/importar', {
    'GET /api/auth/me': loggedIn,
    'GET /api/contacts': () => Response.json({ items: [], nextCursor: null }),
    [route]: send,
  })
  await screen.findByRole('heading', { name: 'Importar clientes' })
  const imports = () => app.requests.filter(({ method }) => method === 'POST')
  const sent = async (index: number) => ((await imports()[index]!.json()) as Sent).contacts
  return { ...app, imports, sent }
}

const field = () => screen.getByLabelText('Lista de clientes')
const button = (name: string) => screen.getByRole('button', { name })
const section = (name: string) => within(screen.getByRole('region', { name }))
const expectAccessible = async () =>
  expect((await axe.run(document.querySelector('main')!)).violations).toEqual([])

async function check(text: string) {
  fireEvent.change(field(), { target: { value: text } })
  await userEvent.click(button('Conferir lista'))
}

const chooseFile = (content: BlobPart, name = 'lista.csv') =>
  userEvent.upload(screen.getByLabelText('Ou escolha um arquivo CSV'), new File([content], name))

test('a lista de clientes leva para a tela', async () => {
  openApp('/clientes', {
    'GET /api/auth/me': loggedIn,
    'GET /api/contacts': () => Response.json({ items: [], nextCursor: null }),
  })

  await userEvent.click(await screen.findByRole('link', { name: 'Importar clientes' }))

  expect(screen.getByTestId('address')).toHaveTextContent('/clientes/importar')
  await expectAccessible()
})

test('mostra o que entendeu e só grava depois da confirmação', async () => {
  const { imports, sent } = await openImport(() => answer(2))

  await check('Nome\tTelefone\nMaria Exemplo\t(88) 99999-0001\nJoão Exemplo\t88999990002')

  expect(screen.getByRole('heading', { name: 'Confira antes de importar' })).toHaveFocus()
  expect(section('Clientes').getAllByRole('listitem')).toHaveLength(2)
  expect(section('Clientes').getByText('Linha 2 · (88) 99999-0001')).toBeVisible()
  expect(screen.getByText(/entram sem aceite/)).toBeVisible()
  expect(screen.getByText(/10 por dia/)).toBeVisible()
  expect(imports()).toHaveLength(0)
  await expectAccessible()

  await userEvent.click(button('Importar 2 clientes'))

  const result = await screen.findByRole('heading', { name: 'Resultado da importação' })
  await waitFor(() => expect(result).toHaveFocus())
  expect(screen.getByText('2 clientes novos entraram.')).toBeVisible()
  expect(await sent(0)).toEqual([
    { name: 'Maria Exemplo', phone: '(88) 99999-0001' },
    { name: 'João Exemplo', phone: '88999990002' },
  ])
  expect(imports()[0]!.headers.get('X-CSRF-Token')).toBe('codigo-de-teste')
  await expectAccessible()
})

test('mostra a linha original de quem falhou e deixa corrigir só essas', async () => {
  const answers = [
    answer(1, 1, ['Linha 2: Informe o telefone com DDD.', 'Linha 4: Nome longo demais.']),
    answer(2),
  ]
  const { sent } = await openImport(() => answers.shift()!)
  await check(
    'Nome;Telefone;Origem\n\nMaria;88999990001;\nJoão;99999-0002;"Feira; 2024"\n\nAna;88999990003;\nBia;88999990004;',
  )
  expect(section('Linhas com problema').getByText(/^Linha 4 · 99999-0002/)).toBeVisible()

  await userEvent.click(button('Importar 3 clientes'))

  expect(await screen.findByText('1 cliente novo entrou.')).toBeVisible()
  expect(screen.getByText(/^1 já tinha cadastro ou estava repetido na lista\.$/)).toBeVisible()
  expect(screen.getByText('2 linhas não entraram.')).toBeVisible()
  const failures = section('Linhas que não entraram').getAllByRole('listitem')
  expect(failures.map((item) => item.textContent)).toEqual([
    'JoãoLinha 4 · 99999-0002 · Origem: Feira; 2024Informe o telefone com DDD.',
    'BiaLinha 7 · 88999990004Nome longo demais.',
  ])
  // A API recebe também o que já estava marcado, e é ela quem decide.
  expect(await sent(0)).toHaveLength(4)

  await userEvent.click(button('Corrigir o que não entrou'))

  expect(screen.getByRole('heading', { name: 'Corrija o que não entrou' })).toHaveFocus()
  expect(section('O que corrigir').getByText(/^Linha 2 · 99999-0002/)).toBeVisible()
  expect(field()).toHaveValue(
    'Nome;Telefone;Origem\nJoão;99999-0002;"Feira; 2024"\nBia;88999990004;',
  )
  await expectAccessible()

  await check('Nome;Telefone;Origem\nJoão;88999990002;"Feira; 2024"\nBia;88999990004;')
  await userEvent.click(button('Importar 2 clientes'))

  expect(await screen.findByText('2 clientes novos entraram.')).toBeVisible()
  expect(await sent(1)).toEqual([
    { name: 'João', phone: '88999990002', source: 'Feira; 2024' },
    { name: 'Bia', phone: '88999990004' },
  ])
})

test('a linha com aspas duvidosas não vai para a API e volta para corrigir', async () => {
  const { sent } = await openImport(() =>
    answer(1, 0, ['Linha 1: Nome recusado.', 'Linha 3: Outro erro.']),
  )
  await check(
    'Ana,88999990003,x\nMaria,88999990001,"Rua A\nCrateús, 88999990009, recado"\nJoão,88999990002,x\nBia,88999990004,x',
  )

  expect(
    section('Linhas com problema').getAllByText(/^Pode ser um pedaço de endereço/),
  ).toHaveLength(2)
  await userEvent.click(button('Importar 3 clientes'))

  // A posição que a API devolve é a do que foi enviado, sem as duvidosas.
  expect(await screen.findByText('4 linhas não entraram.')).toBeVisible()
  expect((await sent(0)).map(({ name }) => name)).toEqual(['Ana', 'João', 'Bia'])
  const failures = section('Linhas que não entraram').getAllByRole('listitem')
  expect(failures.map((item) => item.textContent)).toEqual([
    expect.stringMatching(/^AnaLinha 1 .*Nome recusado\.$/),
    expect.stringMatching(/^MariaLinha 2 .*Se não for, apague a linha\.$/),
    expect.stringMatching(/^CrateúsLinha 3 .*Se não for, apague a linha\.$/),
    expect.stringMatching(/^BiaLinha 5 .*Outro erro\.$/),
  ])
  await expectAccessible()

  await userEvent.click(button('Corrigir o que não entrou'))
  expect(section('O que corrigir').getAllByText(/apague a linha/)).toHaveLength(2)
  const lines = (field() as HTMLTextAreaElement).value.split('\n')
  await check(lines.filter((line) => !line.startsWith('Crateús')).join('\n'))

  expect(button('Importar 3 clientes')).toBeVisible()
  expect(screen.queryByRole('region', { name: 'Linhas com problema' })).not.toBeInTheDocument()
})

test('dois clientes com aspas esquecidas ficam prontos ao tirar as aspas', async () => {
  await openImport(() => answer(2))
  await check('Maria,88999990001,"casa\nJoão,88999990002,apto"')

  expect(section('Linhas com problema').getAllByText(/tire as aspas, se houver/)).toHaveLength(2)
  expect(screen.queryByRole('button', { name: /^Importar/ })).not.toBeInTheDocument()

  await userEvent.click(button('Voltar e corrigir a lista'))
  await check((field() as HTMLTextAreaElement).value.replaceAll('"', ''))

  expect(button('Importar 2 clientes')).toBeVisible()
  expect(screen.queryByRole('region', { name: 'Linhas com problema' })).not.toBeInTheDocument()
})

test('sem nenhuma linha pronta, não oferece importar, e voltar mantém o texto', async () => {
  await openImport(() => answer(0))
  await check('Maria sem telefone')

  expect(screen.queryByRole('button', { name: /^Importar/ })).not.toBeInTheDocument()

  await userEvent.click(button('Voltar e corrigir a lista'))

  expect(field()).toHaveValue('Maria sem telefone')
  expect(screen.getByRole('heading', { name: 'Traga a lista' })).toHaveFocus()
})

test('lista vazia ou acima do limite avisa e não envia nada', async () => {
  const people = (count: number) =>
    Array.from({ length: count }, (_, i) => `Cliente ${i};8899999${1000 + i}`).join('\n')
  const { imports, sent } = await openImport(() => answer(500))

  await check(' \n ')
  expect(field()).toHaveAccessibleDescription(/Cole a lista/)
  expect(field()).toHaveFocus()

  await check(people(501))
  expect(field()).toHaveAccessibleDescription(/A lista tem 501 clientes, e o limite é 500/)
  expect(imports()).toHaveLength(0)

  await check(people(500))
  await userEvent.click(button('Importar 500 clientes'))
  await screen.findByText('500 clientes novos entraram.')
  expect(await sent(0)).toHaveLength(500)
})

test('sem resposta, diz que repetir é seguro e explica o resultado da repetição', async () => {
  let attempts = 0
  const { sent } = await openImport(() => {
    if (++attempts === 1) throw new TypeError('Failed to fetch')
    return answer(0, 1)
  })
  await check('Maria;88999990001')
  await userEvent.click(button('Importar 1 cliente'))

  const alert = await screen.findByRole('alert')
  expect(alert).toHaveTextContent(/Não dá para saber se a lista entrou.*não é repetido/)
  await waitFor(() => expect(alert).toHaveFocus())
  await expectAccessible()

  await userEvent.click(button('Importar 1 cliente'))

  expect(await screen.findByText(/Podem ter entrado na tentativa/)).toBeVisible()
  expect(await sent(1)).toEqual(await sent(0))
})

test('recusa clara da API não diz que a lista pode ter entrado', async () => {
  await openImport(() => Response.json({ title: 'Confira os dados.' }, { status: 400 }))
  await check('Maria;88999990001')
  await userEvent.click(button('Importar 1 cliente'))

  expect(await screen.findByRole('alert')).toHaveTextContent(/^Confira os dados\.$/)
})

test('dois toques no mesmo instante importam uma vez só, e não dá para voltar no meio', async () => {
  let finish!: (response: Response) => void
  const { imports } = await openImport(() => new Promise((resolve) => (finish = resolve)))
  await check('Maria;88999990001')
  const [save, back] = [button('Importar 1 cliente'), button('Voltar e corrigir a lista')]

  act(() => {
    save.click()
    save.click()
    back.click()
  })

  expect(await screen.findByText(/Fique nesta tela/)).toBeVisible()
  await waitFor(() => expect(imports()).toHaveLength(1))
  finish(answer(1))
  await screen.findByText('1 cliente novo entrou.')
  expect(imports()).toHaveLength(1)
})

test('depois de importar, Clientes, a retomada e Hoje esperam a resposta nova', async () => {
  let items: object[] = []
  let deliver!: () => void
  // Depois da importação, nada responde até a entrega: a tela só tem o que ficou na memória.
  let delivery = Promise.resolve()
  const afterDelivery = (body: () => object) => async () => {
    await delivery
    return Response.json(body())
  }
  const app = openApp('/hoje', {
    'GET /api/auth/me': loggedIn,
    'GET /api/day': afterDelivery(() => ({ date: '2027-03-11', handoffs: [], actions: [] })),
    'GET /api/contacts': afterDelivery(() => ({ items, nextCursor: null })),
    'GET /api/reactivation/candidates': afterDelivery(() => ({ items: [], nextCursor: null })),
    'GET /api/reactivation/batches/latest': () => new Response(null, { status: 204 }),
    'GET /api/reactivation/template': () => Response.json({ body: 'Olá!' }),
    [route]: () => {
      items = [{ id: 'a', name: 'Maria', phone: '+5588999990001', stage: 'New' }]
      delivery = new Promise((resolve) => (deliver = resolve))
      return answer(1)
    },
  })
  const open = (name: string) => userEvent.click(screen.getByRole('link', { name }))
  const expectOnlyLoading = (old: string) => {
    expect(screen.queryByText(old)).not.toBeInTheDocument()
    expect(screen.getByText('Carregando…')).toBeVisible()
  }
  const [emptyDay, noContacts, noCandidates] = [
    'Nada atrasado e nada para hoje.',
    'Você ainda não cadastrou clientes.',
    'Nenhum cliente antigo para retomar agora.',
  ]
  await screen.findByText(emptyDay)
  await open('Clientes')
  await screen.findByText(noContacts)
  await open('Retomar clientes antigos')
  await screen.findByText(noCandidates)
  await open('Voltar para clientes')
  await open('Importar clientes')
  await check('Maria;88999990001')
  await userEvent.click(button('Importar 1 cliente'))
  await userEvent.click(await screen.findByRole('link', { name: 'Ver clientes' }))

  expectOnlyLoading(noContacts)
  await open('Retomar clientes antigos')
  expectOnlyLoading(noCandidates)
  await open('Hoje')
  expectOnlyLoading(emptyDay)

  await open('Clientes')
  deliver()
  expect(await screen.findByText('Maria')).toBeVisible()
  // O que foi enviado também tem dados dos clientes, e não fica guardado.
  await waitFor(() => expect(app.queryClient.getMutationCache().getAll()).toEqual([]))
})

test('sessão encerrada volta para a entrada sem guardar a lista', async () => {
  const { queryClient } = await openImport(loggedOut)
  await check('Maria;88999990001')
  await userEvent.click(button('Importar 1 cliente'))

  expect(await screen.findByRole('button', { name: 'Entrar' })).toBeVisible()
  await waitFor(() => expect(queryClient.getMutationCache().getAll()).toEqual([]))
  expect(document.body).not.toHaveTextContent('Maria')
})

test.each([
  [
    'UTF-8 com a marca do Excel',
    new TextEncoder().encode('\uFEFF"Nome";"Telefone"\r\n"João";"88999990001"'),
  ],
  [
    'Windows-1252',
    Uint8Array.from('Nome;Telefone\r\nJo\xE3o;88999990001', (letter) => letter.charCodeAt(0)),
  ],
])('arquivo CSV em %s vai direto para a conferência', async (_, content) => {
  await openImport(() => answer(1))

  await chooseFile(content)

  const preview = await screen.findByRole('heading', { name: 'Confira antes de importar' })
  await waitFor(() => expect(preview).toHaveFocus())
  expect(section('Clientes').getByText('João')).toBeVisible()
  expect(section('Clientes').getByText('Linha 2 · 88999990001')).toBeVisible()
})

test('arquivo que não é texto ou grande demais avisa e mantém o que foi colado', async () => {
  await openImport(() => answer(0))
  fireEvent.change(field(), { target: { value: 'Maria;88999990001' } })

  await chooseFile('PK\x03\x04\x00\x00', 'clientes.xlsx')
  await waitFor(() => expect(field()).toHaveAccessibleDescription(/copie as linhas e cole aqui/))
  expect(field()).toHaveFocus()

  await chooseFile('a'.repeat(2 * 1024 * 1024 + 1))
  await waitFor(() => expect(field()).toHaveAccessibleDescription(/grande demais/))
  expect(field()).toHaveValue('Maria;88999990001')
  expect(button('Conferir lista')).toBeEnabled()
})

test.each([
  [['Telefone recusado pela operadora.'], ['Telefone recusado pela operadora.'], 0],
  [['Linha 9: Fora da lista.'], ['Linha 9: Fora da lista.'], 0],
  [['Linha 1: Ruim.', 'Outro formato.'], ['Outro formato.'], 1],
])('falha que não se liga a uma linha aparece como veio: %j', async (invalid, others, linked) => {
  await openImport(() => answer(2 - invalid.length, 0, invalid))
  await check('Maria;88999990001\nJoão;88999990002')
  await userEvent.click(button('Importar 2 clientes'))

  const count = invalid.length === 1 ? '1 linha não entrou.' : '2 linhas não entraram.'
  expect(await screen.findByText(count)).toBeVisible()
  const shown = section('Outros avisos do sistema').getAllByRole('listitem')
  expect(shown.map((item) => item.textContent)).toEqual(others)
  expect(screen.queryAllByRole('button', { name: 'Corrigir o que não entrou' })).toHaveLength(
    linked,
  )
  await expectAccessible()
})

test('a conferência diz quais colunas não serão importadas', async () => {
  await openImport(() => answer(1))

  await check('Nome;Telefone;Bairro;Renda\nMaria;88999990001;Centro;1000')

  expect(screen.getByText(/não serão importadas: Bairro, Renda\.$/)).toBeVisible()
})
