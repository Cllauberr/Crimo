import { formatCount } from './formatCount'

const minute = 60
const hour = 60 * minute
const day = 24 * hour

/** No máximo duas partes, como "1 minuto e 30 segundos" ou "2 dias e 3 horas". */
export function formatDuration(seconds: number) {
  if (seconds < 1) return 'Menos de 1 segundo'

  // Arredonda antes de separar, para nunca mostrar "60 segundos" nem "24 horas".
  let total = Math.round(seconds)
  if (total >= hour) total = Math.round(total / minute) * minute
  if (total >= day) total = Math.round(total / hour) * hour

  const parts: [number, string, string][] = [
    [Math.floor(total / day), 'dia', 'dias'],
    [Math.floor((total % day) / hour), 'hora', 'horas'],
    [Math.floor((total % hour) / minute), 'minuto', 'minutos'],
    [total % minute, 'segundo', 'segundos'],
  ]
  return parts
    .filter(([count]) => count > 0)
    .map(([count, one, many]) => formatCount(count, one, many))
    .join(' e ')
}
