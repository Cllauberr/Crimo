/** Todas as datas aparecem no fuso do corretor, mesmo se o aparelho estiver em outro (RNF-016). */
const timeZone = 'America/Fortaleza'
/** Fortaleza não tem horário de verão. */
const offset = '-03:00'

const fullFormat = new Intl.DateTimeFormat('pt-BR', {
  timeZone,
  weekday: 'short',
  day: '2-digit',
  month: '2-digit',
  year: 'numeric',
  hour: '2-digit',
  minute: '2-digit',
})
// O formato sueco é igual ao dos campos de data e hora: "2027-03-11 09:00".
const inputFormat = new Intl.DateTimeFormat('sv-SE', {
  timeZone,
  dateStyle: 'short',
  timeStyle: 'short',
})

export function formatDateTime(value: string) {
  return fullFormat.format(new Date(value))
}

export function toInputs(value: string | Date) {
  const [date = '', time = ''] = inputFormat.format(new Date(value)).split(' ')
  return { date, time }
}

export function fromInputs(date: string, time: string) {
  return `${date}T${time}:00${offset}`
}
