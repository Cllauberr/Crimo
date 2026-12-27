import { randomUUID } from 'node:crypto'
import { runApiCommand } from './app'

export type Broker = { name: string; email: string; password: string }

/** Cada teste tem o seu corretor, então nenhum vê os clientes do outro. */
export async function createBroker(): Promise<Broker> {
  const broker = {
    name: 'Corretor Exemplo',
    email: `${randomUUID()}@exemplo.test`,
    password: 'senha ficticia 123',
  }
  await runApiCommand('criar-corretor', [broker.name, broker.email, broker.password])
  return broker
}
