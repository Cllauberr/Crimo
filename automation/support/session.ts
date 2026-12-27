import { expect, type APIRequestContext } from '@playwright/test'
import type { components } from '../../web/src/api/schema'
import type { Broker } from './broker'

export type Schemas = components['schemas']

type Method = 'GET' | 'POST' | 'PUT' | 'PATCH'

/** O corretor com a sessão aberta, falando direto com a API. */
export class Session {
  private readonly request: APIRequestContext
  private readonly broker: Broker
  private csrfToken = ''

  private constructor(request: APIRequestContext, broker: Broker) {
    this.request = request
    this.broker = broker
  }

  static async open(request: APIRequestContext, broker: Broker) {
    const session = new Session(request, broker)
    await session.logIn()
    return session
  }

  /** Use de novo quando o tempo passar: a sessão vence. */
  async logIn() {
    const { email, password } = this.broker
    const response = await this.request.post('/api/auth/login', { data: { email, password } })
    expect(response.status()).toBe(200)
    this.csrfToken = ((await response.json()) as Schemas['Session']).csrfToken
  }

  /** Sem conferir o resultado, para os testes que esperam uma recusa. */
  send(method: Method, path: string, data?: object, csrfToken = this.csrfToken) {
    return this.request.fetch(path, { method, data, headers: { 'X-CSRF-Token': csrfToken } })
  }

  /** Para o que precisa dar certo. Devolve a resposta. */
  async call<Answer>(method: Method, path: string, data?: object) {
    const response = await this.send(method, path, data)
    expect(response.ok(), `${method} ${path}: ${response.status()}`).toBe(true)
    return (await response.json()) as Answer
  }

  createContact(contact: Schemas['ContactCreate']) {
    return this.call<Schemas['Contact']>('POST', '/api/contacts', contact)
  }

  getContact(contactId: string) {
    return this.call<Schemas['ContactDetail']>('GET', `/api/contacts/${contactId}`)
  }

  getDay() {
    return this.call<Schemas['Day']>('GET', '/api/day')
  }
}
