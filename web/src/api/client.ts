import createClient from 'openapi-fetch'
import type { components, paths } from './schema'

let csrfToken: string | undefined

/** Toda escrita precisa deste código, que chega junto com a sessão. */
export function setCsrfToken(token: string | undefined) {
  csrfToken = token
}

export const api = createClient<paths>({
  baseUrl: window.location.origin,
  fetch: (request) => globalThis.fetch(request),
})

api.use({
  onRequest({ request }) {
    if (csrfToken && request.method !== 'GET') {
      request.headers.set('X-CSRF-Token', csrfToken)
    }
    return request
  },
})

type Problem = Partial<components['schemas']['Problem']>

/** Erro com texto pronto para mostrar ao corretor. */
export class ApiError extends Error {
  readonly status: number
  readonly detail: string | undefined
  readonly fields: Record<string, string[] | undefined>
  /** No telefone repetido, o cadastro que já usa o número. */
  readonly contactId: string | undefined

  constructor(body: unknown, status: number) {
    // Sem a API no ar, quem responde é o servidor da página, com um corpo que não é do contrato.
    const problem: Problem = typeof body === 'object' && body !== null ? body : {}
    super(problem.title ?? 'O sistema não respondeu. Tente de novo em instantes.')
    this.status = status
    this.detail = problem.detail
    this.fields = problem.errors ?? {}
    this.contactId = problem.contactId
  }
}

export function describeError(error: Error) {
  // O navegador lança TypeError quando o pedido nem chega ao servidor.
  if (error instanceof TypeError) {
    return {
      title: 'Sem conexão. Confira a internet e tente de novo.',
      detail: undefined,
      fields: {},
    }
  }

  const { message, detail, fields } = error instanceof ApiError ? error : new ApiError(undefined, 0)
  return { title: message, detail, fields }
}
