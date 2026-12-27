import type { components } from '../api/schema'

export type Stage = components['schemas']['Stage']

/** Etapas do funil (RN-015), na ordem em que o cliente avança. */
export const stageLabels: Record<Stage, string> = {
  New: 'Novo',
  InService: 'Em atendimento',
  Qualified: 'Qualificado',
  Visit: 'Visita',
  Negotiation: 'Negociação',
  Won: 'Venda concluída',
  Lost: 'Perdido',
}

export const stages = Object.keys(stageLabels) as Stage[]
