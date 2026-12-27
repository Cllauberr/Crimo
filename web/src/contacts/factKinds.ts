import type { components } from '../api/schema'

type FactKind = components['schemas']['FactKind']

/** Dados de qualificação (RN-018), na ordem em que aparecem na ficha. */
export const factLabels: Record<FactKind, string> = {
  Interest: 'Interesse',
  Region: 'Região',
  PropertyType: 'Tipo de imóvel',
  PurchaseTimeframe: 'Quando quer comprar',
  DeclaredIncome: 'Renda',
  FamilyIncome: 'Renda da família',
  Occupation: 'Profissão',
  IncomeType: 'Tipo de renda',
  PaysRent: 'Paga aluguel',
  FirstProperty: 'Primeiro imóvel',
  Fgts: 'FGTS',
  DownPayment: 'Entrada',
}

export const factKinds = Object.keys(factLabels) as FactKind[]
