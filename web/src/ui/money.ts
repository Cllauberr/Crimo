const moneyFormat = new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' })
const inputFormat = new Intl.NumberFormat('pt-BR', { minimumFractionDigits: 2 })
// Ponto só de milhar e vírgula só de centavos: "100.50" poderia ser cem ou cem mil.
const moneyPattern = /^(?:R\$)?\s*([1-9]\d{0,2}(?:\.\d{3})+|\d+)(?:,(\d{1,2}))?$/

export function formatMoney(value: number) {
  return moneyFormat.format(value)
}

export function toMoneyInput(value: number) {
  return inputFormat.format(value)
}

/** Devolve nada quando o texto não é um valor escrito à brasileira. */
export function parseMoney(text: string) {
  const [, reais, centavos = '0'] = moneyPattern.exec(text.trim()) ?? []
  return reais === undefined ? undefined : Number(`${reais.replaceAll('.', '')}.${centavos}`)
}
