import { createHmac, randomUUID } from 'node:crypto'
import { setTimeout } from 'node:timers/promises'
import { expect, type APIRequestContext } from '@playwright/test'
import { apiEnvironment, apiUrl, runApiCommand } from './app'
import type { Broker } from './broker'
import { getNow } from './clock'
import type { Schemas, Session } from './session'

type SendOptions = {
  /** Repita para fazer o papel do WhatsApp quando ele entrega a mesma mensagem duas vezes. */
  id?: string
  secret?: string
}

/** Liga um número fictício do WhatsApp ao corretor: sem mensagem, o simulador do terminal só faz isso. */
export async function connectNumber(broker: Broker) {
  await runApiCommand('simular-cliente', [broker.email, 'Maria Exemplo', '88999990001', ''])
}

/** Cliente fictício que escreve pelo WhatsApp. A mensagem entra assinada, pelo mesmo caminho de uma real. */
export class Customer {
  readonly name = 'Maria Exemplo'
  readonly phone = '+5588999990001'
  private readonly request: APIRequestContext
  private readonly session: Session
  private readonly phoneNumberId: string

  private constructor(request: APIRequestContext, session: Session, phoneNumberId: string) {
    this.request = request
    this.session = session
    this.phoneNumberId = phoneNumberId
  }

  static async create(request: APIRequestContext, broker: Broker, session: Session) {
    await connectNumber(broker)
    const { brokerId } = await session.call<Schemas['Session']>('GET', '/api/auth/me')
    return new Customer(request, session, `simulado-${brokerId.replaceAll('-', '')}`)
  }

  /** Devolve a resposta do recebimento, para os testes que esperam uma recusa. */
  async send(text: string, { id = `wamid.automacao.${randomUUID()}`, secret }: SendOptions = {}) {
    const number = this.phone.slice(1)
    const sentAt = await getNow(this.request)
    const value = {
      messaging_product: 'whatsapp',
      metadata: { display_phone_number: 'simulado', phone_number_id: this.phoneNumberId },
      contacts: [{ profile: { name: this.name }, wa_id: number }],
      messages: [
        {
          from: number,
          id,
          timestamp: String(Math.floor(sentAt.getTime() / 1000)),
          type: 'text',
          text: { body: text },
        },
      ],
    }
    const body = JSON.stringify({
      object: 'whatsapp_business_account',
      entry: [{ id: 'simulado', changes: [{ field: 'messages', value }] }],
    })
    const key = secret ?? apiEnvironment().WhatsApp__AppSecret!
    const signature = createHmac('sha256', key).update(body).digest('hex')
    return this.request.post(`${apiUrl}/webhooks/whatsapp`, {
      data: Buffer.from(body),
      headers: { 'Content-Type': 'application/json', 'X-Hub-Signature-256': `sha256=${signature}` },
    })
  }

  /** O WhatsApp informa a hora só em segundos: no mesmo segundo, a ordem com a mensagem anterior se perderia. */
  async say(text: string) {
    await setTimeout(1_100)
    expect((await this.send(text)).status()).toBe(200)
  }

  /** O cadastro que nasceu da primeira mensagem. */
  async getContact() {
    const { items } = await this.session.call<Schemas['ContactPage']>('GET', '/api/contacts')
    expect(items).toHaveLength(1)
    return items[0]!
  }

  /** Da mais antiga para a mais nova, como na tela. */
  async getMessages() {
    const { id } = await this.getContact()
    const { items } = await this.session.call<Schemas['MessagePage']>(
      'GET',
      `/api/contacts/${id}/messages`,
    )
    return items.toReversed()
  }

  /** Espera a conversa ficar só com estes autores, nesta ordem, e devolve o texto da última mensagem. */
  async expectConversation(authors: Schemas['Message']['author'][]) {
    await expect
      .poll(async () => (await this.getMessages()).map((message) => message.author), {
        timeout: 30_000,
      })
      .toEqual(authors)
    return (await this.getMessages()).at(-1)?.body ?? ''
  }
}
