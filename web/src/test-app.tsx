import { QueryClientProvider } from '@tanstack/react-query'
import { render } from '@testing-library/react'
import { MemoryRouter, useLocation, useNavigate } from 'react-router'
import { vi } from 'vitest'
import { createQueryClient } from './api/queryClient'
import { App } from './App'

export const session = {
  brokerId: '0197a1c0-0000-7000-8000-000000000001',
  name: 'Corretor Exemplo',
  csrfToken: 'codigo-de-teste',
}
export const loggedOut = () =>
  Response.json({ title: 'Entre na sua conta.', status: 401 }, { status: 401 })
export const loggedIn = () => Response.json(session)

const quietDay = () => Response.json({ date: '2027-03-11', handoffs: [], actions: [] })

const noMessages = () => Response.json({ items: [], nextCursor: null })
/** O que várias telas pedem. Só os testes dessas partes precisam de outra resposta. */
const usualAnswers: [RegExp, () => Response][] = [
  [/^GET \/api\/day$/, quietDay],
  [/^GET \/api\/contacts\/[^/]+\/messages$/, noMessages],
  [/^GET \/api\/settings\/ai$/, () => Response.json({ isEnabled: true })],
]

type Answers = Record<string, (request: Request) => Response | Promise<Response>>

/** Abre o app inteiro com respostas combinadas no lugar da API. */
export function openApp(path: string, answers: Answers) {
  const requests: Request[] = []
  vi.stubGlobal('fetch', async (request: Request) => {
    requests.push(request.clone())
    const route = `${request.method} ${new URL(request.url).pathname}`
    const answer = answers[route] ?? usualAnswers.find(([pattern]) => pattern.test(route))?.[1]
    if (!answer) throw new Error(`Sem resposta para ${request.method} ${request.url}`)
    return answer(request)
  })
  const queryClient = createQueryClient()
  queryClient.setDefaultOptions({
    ...queryClient.getDefaultOptions(),
    queries: { ...queryClient.getDefaultOptions().queries, retry: false },
  })
  render(
    <QueryClientProvider client={queryClient}>
      <MemoryRouter initialEntries={[path]}>
        <App />
        <BrowserBar />
      </MemoryRouter>
    </QueryClientProvider>,
  )
  return { requests, queryClient }
}

/** Faz o papel da barra do navegador: mostra o endereço e volta. */
function BrowserBar() {
  const navigate = useNavigate()
  const { pathname, search } = useLocation()
  return (
    <div data-browser-bar>
      <div data-testid="address">{pathname + search}</div>
      <button type="button" onClick={() => navigate(-1)}>
        Voltar do navegador
      </button>
    </div>
  )
}
