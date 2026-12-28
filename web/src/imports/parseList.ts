export type ListRow = {
  /** Posição na planilha ou no texto, a partir de 1, contando cabeçalho e linhas vazias. */
  line: number
  name: string
  phone: string
  source?: string
  problem?: string
}

type Columns = { name: number; phone: number; source: number }

/** Entende uma lista colada de planilha, um CSV ou um texto com nome e telefone em cada linha. */
export function parseList(text: string): ListRow[] {
  const rows = splitCells(text, findSeparator(text))
    .map((cells, index) => ({ line: index + 1, cells }))
    .filter(({ cells }) => cells.some(Boolean))
  const columns = rows[0] && findColumns(rows[0].cells)

  return rows.slice(columns ? 1 : 0).map(({ line, cells }) => {
    const contact = columns ? pickColumns(cells, columns) : guessContact(cells)
    return { line, ...contact, problem: findProblem(contact.name, contact.phone) }
  })
}

/** Devolve as linhas ao formato que `parseList` lê, para o corretor corrigir só elas. */
export function toListText(rows: ListRow[]) {
  return [
    'Nome;Telefone;Origem',
    ...rows.map(({ name, phone, source = '' }) => [name, phone, source].map(toCell).join(';')),
  ].join('\n')
}

function toCell(value: string) {
  return /[";]/.test(value) ? `"${value.replaceAll('"', '""')}"` : value
}

/** O separador é o que aparece em mais linhas: um nome pode ter vírgula no meio. */
function findSeparator(text: string) {
  const lines = text.replace(/"[^"]*"/g, '').split(/[\r\n]+/)
  const count = (separator: string) => lines.filter((line) => line.includes(separator)).length
  return ['\t', ';', ','].reduce((best, next) => (count(next) > count(best) ? next : best))
}

function splitCells(text: string, separator: string) {
  // Aspas só valem quando fecham no fim da coluna. Soltas, elas engoliriam as linhas seguintes.
  const cell = new RegExp(
    `(?: *"([^"]*(?:""[^"]*)*)" *(?=[${separator}\\r\\n]|$)|([^${separator}\\r\\n]*))(${separator}|\\r\\n?|\\n|$)`,
    'y',
  )
  const rows: string[][] = [[]]
  let end: string | undefined

  do {
    const [, quoted, plain = '', ending] = cell.exec(text) ?? []
    rows.at(-1)!.push(cleanCell(quoted?.replaceAll('""', '"') ?? plain))
    if (ending && ending !== separator) rows.push([])
    end = ending
  } while (end)

  return rows
}

/** Tira também o apóstrofo que a exportação põe na frente do que a planilha leria como fórmula. */
function cleanCell(value: string) {
  return value
    .replace(/\s+/g, ' ')
    .trim()
    .replace(/^'(?=[\s\d(=+\-@＝＋－＠])/, '')
    .trim()
}

/** Devolve nada quando a primeira linha já é um cliente, e não um cabeçalho. */
function findColumns(cells: string[]): Columns | undefined {
  if (cells.some(isPhone)) return undefined
  const titles = cells.map((cell) => cell.normalize('NFD').replace(/\p{M}/gu, '').toLowerCase())
  const find = (pattern: RegExp, except = -1) =>
    titles.findIndex((title, index) => index !== except && pattern.test(title))
  const firstFound = (...positions: number[]) => positions.find((index) => index >= 0) ?? -1

  // "Contato" pode ser o nome ou o telefone: só vale quando falta um título mais claro.
  const phone = firstFound(
    find(/^(telefone|tel|fone|celular|cel|whatsapp|whats|zap|phone)\b/),
    find(/^numero\b/),
    find(/^contato\b/),
  )
  const name = firstFound(find(/^(nome|cliente|name)\b/), find(/^contato\b/, phone))
  if (phone < 0 || name < 0) return undefined
  return { name, phone, source: find(/^origem\b/) }
}

function pickColumns(cells: string[], columns: Columns) {
  return {
    name: cells[columns.name] ?? '',
    phone: cells[columns.phone] ?? '',
    source: cells[columns.source] || undefined,
  }
}

function guessContact(cells: string[]) {
  const phoneAt = cells.findIndex(isPhone)
  if (phoneAt >= 0) {
    const others = cells.filter((cell, index) => index !== phoneAt && cell)
    return {
      // Uma coluna só de números costuma ser a contagem da planilha.
      name: others.find((cell) => /\p{L}/u.test(cell)) ?? others[0] ?? '',
      phone: cells[phoneAt]!,
    }
  }

  // "Maria 88 99999-0001" ou "Maria - (88) 99999-0001", tudo na mesma coluna.
  const [first = '', ...rest] = cells.filter(Boolean)
  const [, name, phone] =
    /^(.*?)[\s:;,\p{Pd}\p{Cf}]*([+(\d][\d\s().\p{Pd}\p{Cf}]{7,})$/u.exec(first) ?? []
  if (phone && isPhone(phone)) return { name: name ?? '', phone }
  return { name: first, phone: rest[0] ?? '' }
}

/** Copiado de outros aplicativos, o telefone traz hífens especiais e marcas invisíveis. */
function isPhone(cell: string) {
  return /^[\d\s().+\p{Pd}\p{Cf}]+$/u.test(cell) && countDigits(cell) >= 8
}

/** Só o que a API recusa com certeza. O resto é ela quem confere, e a tela mostra depois. */
function findProblem(name: string, phone: string) {
  if (!name) return 'Informe o nome.'
  if (!phone) return 'Informe o telefone.'
  if (!phone.includes('+') && countDigits(phone) < 10) return 'Informe o telefone com DDD.'
  return undefined
}

function countDigits(text: string) {
  return text.replace(/\D/g, '').length
}
