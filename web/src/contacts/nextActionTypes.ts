import type { components } from '../api/schema'

export type ActionType = components['schemas']['ActionType']

export const actionLabels: Record<ActionType, string> = {
  BrokerTask: 'Tarefa',
  FollowUp: 'Retomar conversa',
}
