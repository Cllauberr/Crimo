import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, test } from 'vitest'
import { loggedIn, openApp } from '../test-app'
import { parseMoney } from '../ui/money'
import type { Faq, Property } from './knowledge'

const house: Property = {
  id: '0197a1c0-0000-7000-8000-0000000000b1',
  name: 'Residencial Exemplo',
  type: 'Casa',
  neighborhood: 'Bairro Exemplo',
  price: 100000.5,
  isAvailable: false,
  notes: null,
}
const visit: Faq = {
  id: '0197a1c0-0000-7000-8000-0000000000c1',
  question: 'Aceita visita?',
  answer: 'Sim, com hora marcada.',
  isActive: false,
}
const session = { 'GET /api/auth/me': loggedIn }
const itemsOf = (...items: unknown[]) => Response.json({ items })
const sentWith = (requests: Request[], method: string) =>
  requests.find((request) => request.method === method)!.json()

test.each([
  ['150000', 150000],
  ['150.000', 150000],
  ['R$ 1.150.000,5', 1150000.5],
  [' 150.000,50 ', 150000.5],
  ['0,50', 0.5],
  ['100.50', undefined],
  ['0.500', undefined],
  ['00.100', undefined],
  ['1.50.000', undefined],
  ['150,000', undefined],
  ['150 mil', undefined],
  ['-1', undefined],
  ['', undefined],
])('o valor "%s" vira %s', (text, value) => {
  expect(parseMoney(text)).toBe(value)
})

test('a lista de imóveis mostra valor, bairro e o que está indisponível', async () => {
  openApp('/imoveis', { ...session, 'GET /api/properties': () => itemsOf(house) })

  const item = await screen.findByRole('link', { name: /Residencial Exemplo/ })

  expect(item).toHaveTextContent('Casa · Bairro Exemplo')
  expect(item).toHaveTextContent('R$ 100.000,50')
  expect(item).toHaveTextContent('Indisponível')
})

test('cadastra imóvel e volta para a lista atualizada', async () => {
  const items: Property[] = []
  const { requests } = openApp('/imoveis', {
    ...session,
    'GET /api/properties': () => itemsOf(...items),
    'POST /api/properties': async (request) => {
      items.push({ ...house, ...(await request.json()) })
      return Response.json(items[0], { status: 201 })
    },
  })
  expect(await screen.findByText('Você ainda não cadastrou imóveis.')).toBeInTheDocument()
  await userEvent.click(screen.getByRole('link', { name: 'Novo imóvel' }))
  await userEvent.type(screen.getByLabelText('Nome'), 'Casa Exemplo')
  await userEvent.type(screen.getByLabelText('Tipo'), 'Casa')
  await userEvent.type(screen.getByLabelText('Bairro'), 'Centro')
  await userEvent.type(screen.getByLabelText('Valor em reais'), '100.50')
  await userEvent.click(screen.getByLabelText('Observação'))
  await userEvent.paste('2 quartos\tárea 60\n1 vaga')

  await userEvent.click(screen.getByRole('button', { name: 'Salvar' }))

  const price = screen.getByLabelText('Valor em reais')
  expect(price).toHaveFocus()
  expect(price).toHaveAccessibleDescription('Escreva o valor como 150.000 ou 150.000,50.')
  expect(requests.some((request) => request.method === 'POST')).toBe(false)

  await userEvent.clear(price)
  await userEvent.type(price, '150.000')
  await userEvent.click(screen.getByRole('button', { name: 'Salvar' }))

  expect(await screen.findByRole('link', { name: /Casa Exemplo/ })).toHaveTextContent(
    'R$ 150.000,00',
  )
  expect(await sentWith(requests, 'POST')).toEqual({
    name: 'Casa Exemplo',
    type: 'Casa',
    neighborhood: 'Centro',
    price: 150000,
    isAvailable: true,
    notes: '2 quartos área 60\n1 vaga',
  })
})

test('edita imóvel a partir do cadastro atual e não mostra o preço antigo ao voltar', async () => {
  let answerList: () => Response | Promise<Response> = () => itemsOf(house)
  const { requests } = openApp('/imoveis', {
    ...session,
    'GET /api/properties': () => answerList(),
    [`PUT /api/properties/${house.id}`]: async (request) =>
      Response.json({ ...house, ...(await request.json()) }),
  })
  await userEvent.click(await screen.findByRole('link', { name: /Residencial/ }))
  const price = await screen.findByLabelText('Valor em reais')
  expect(price).toHaveValue('100.000,50')
  expect(screen.getByLabelText('Disponível')).not.toBeChecked()
  let respond = (response: Response): void => void response
  answerList = () => new Promise((resolve) => (respond = resolve))

  await userEvent.clear(price)
  await userEvent.type(price, '95.000')
  await userEvent.click(screen.getByLabelText('Disponível'))
  await userEvent.click(screen.getByRole('button', { name: 'Salvar' }))

  expect(await screen.findByRole('heading', { name: 'Imóveis' })).toBeInTheDocument()
  expect(screen.getByText('Carregando…')).toBeInTheDocument()
  expect(await sentWith(requests, 'PUT')).toMatchObject({ price: 95000, isAvailable: true })
  await waitFor(() => {
    respond(itemsOf({ ...house, price: 95000 }))
    expect(screen.getByText('R$ 95.000,00')).toBeInTheDocument()
  })
})

test('erro da API aparece no campo, sem perder o digitado', async () => {
  openApp(`/imoveis/${house.id}`, {
    ...session,
    'GET /api/properties': () => itemsOf(house),
    [`PUT /api/properties/${house.id}`]: () =>
      Response.json(
        {
          title: 'Confira os dados enviados.',
          status: 400,
          errors: { price: ['Informe um valor maior que zero.'] },
        },
        { status: 400 },
      ),
  })
  const price = await screen.findByLabelText('Valor em reais')
  await userEvent.clear(price)
  await userEvent.type(price, '0')

  await userEvent.click(screen.getByRole('button', { name: 'Salvar' }))

  const alert = await screen.findByRole('alert')
  await waitFor(() => expect(alert).toHaveFocus())
  expect(price).toHaveAccessibleDescription('Informe um valor maior que zero.')
  expect(price).toHaveValue('0')
})

test('imóvel que não existe mostra aviso, e não um formulário vazio', async () => {
  openApp('/imoveis/outro', { ...session, 'GET /api/properties': () => itemsOf(house) })

  expect(await screen.findByRole('alert')).toHaveTextContent('Não encontrado.')
  expect(screen.queryByRole('button', { name: 'Salvar' })).not.toBeInTheDocument()
})

test('cadastra pergunta', async () => {
  const { requests } = openApp('/perguntas/novo', {
    ...session,
    'GET /api/faqs': () => itemsOf(visit),
    'POST /api/faqs': () => Response.json(visit, { status: 201 }),
  })
  await userEvent.type(await screen.findByLabelText('Pergunta'), 'Aceita visita?')
  await userEvent.type(screen.getByLabelText('Resposta'), 'Sim.{Enter}Com hora marcada.')
  await userEvent.click(screen.getByLabelText('Ativa'))

  await userEvent.click(screen.getByRole('button', { name: 'Salvar' }))

  expect(await screen.findByRole('link', { name: /Aceita visita/ })).toHaveTextContent('Inativa')
  expect(await sentWith(requests, 'POST')).toEqual({
    question: 'Aceita visita?',
    answer: 'Sim.\nCom hora marcada.',
    isActive: false,
  })
})

test('edita pergunta', async () => {
  const { requests } = openApp(`/perguntas/${visit.id}`, {
    ...session,
    'GET /api/faqs': () => itemsOf(visit),
    [`PUT /api/faqs/${visit.id}`]: () => Response.json(visit),
  })
  const answer = await screen.findByLabelText('Resposta')
  expect(answer).toHaveValue('Sim, com hora marcada.')
  await userEvent.clear(answer)
  await userEvent.type(answer, 'Não.')

  await userEvent.click(screen.getByRole('button', { name: 'Salvar' }))

  expect(await screen.findByRole('heading', { name: 'Perguntas' })).toBeInTheDocument()
  expect(await sentWith(requests, 'PUT')).toEqual({
    question: 'Aceita visita?',
    answer: 'Não.',
    isActive: false,
  })
})
