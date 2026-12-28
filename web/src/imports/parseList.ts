export type ListRow = {
  /** Posição na planilha ou no texto, a partir de 1, contando cabeçalho e linhas vazias. */
  line: number
  name: string
  phone: string
  source?: string
  problem?: string
  /** Pode ter nome e telefone válidos e ainda assim estar errada: só entra depois de corrigida. */
  isDoubtful?: boolean
}

export type ContactList = {
  rows: ListRow[]
  /** Colunas com algum conteúdo que não vai para o cadastro. */
  unusedColumns: string[]
}

/** Posições das colunas. As de telefone vêm por ordem de preferência. */
type Columns = { name: number; surname: number; phones: number[]; source: number }

type FoundContact = {
  name: string
  phone: string
  source?: string
  /** Posições das colunas aproveitadas. */
  used: (number | undefined)[]
}

type SplitRow = { cells: string[]; isDoubtful?: boolean }

const doubt =
  'Confira as aspas e as quebras de linha: pode haver dois clientes juntos ou um endereço cortado.'

/** Acima disso, a coluna não é um nome com telefone, e procurar travaria a tela. */
const maxGuessLength = 500

/** Entende uma lista colada de planilha, um CSV ou um texto com nome e telefone em cada linha. */
export function parseList(text: string): ContactList {
  const lines = splitCells(text, findSeparator(text))
    .map((row, index) => ({ line: index + 1, ...row }))
    .filter(({ cells }) => cells.some(Boolean))
  const header = lines[0]?.cells ?? []
  const columns = findColumns(header)
  const cpfAt = header.findIndex((cell) => /^cpf\b/i.test(cell))
  const unused = new Set<number>()

  const rows = lines.slice(columns ? 1 : 0).map(({ line, cells, isDoubtful }) => {
    const { used, ...contact } = columns ? pickColumns(cells, columns) : guessContact(cells, cpfAt)
    cells.forEach((cell, index) => {
      if (cell && !used.includes(index)) unused.add(index)
    })
    if (isDoubtful) return { line, ...contact, problem: doubt, isDoubtful }
    return { line, ...contact, problem: findProblem(contact.name, contact.phone) }
  })

  const unusedColumns = [...unused]
    .sort((one, other) => one - other)
    .map((index) => (columns && header[index]) || `coluna ${index + 1}`)
  return { rows, unusedColumns }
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

function splitCells(text: string, separator: string): SplitRow[] {
  const ending = `(${separator}|\\r\\n?|\\n|$)`
  // Aspas só valem quando fecham no fim da coluna. Soltas, elas engoliriam as linhas seguintes.
  const quotedCell = new RegExp(` *"([^"]*(?:""[^"]*)*)" *${ending}`, 'y')
  const plainCell = new RegExp(`([^${separator}\\r\\n]*)${ending}`, 'y')
  const rows: SplitRow[] = [{ cells: [] }]
  let position = 0
  let doubtEnd = 0
  let end: string | undefined

  do {
    quotedCell.lastIndex = plainCell.lastIndex = position
    const quoted = quotedCell.exec(text)
    const row = rows.at(-1)!
    const reading = quoted && readQuotes(quoted[1]!, quoted[2]!, row.cells, separator)
    const isQuoted = quoted && reading !== 'cut'
    if (reading === 'doubtful' || reading === 'cut') row.isDoubtful = true
    if (quoted && reading === 'cut') doubtEnd = Math.max(doubtEnd, position + quoted[0].length)
    const [all = '', content = '', found] = (isQuoted ? quoted : plainCell.exec(text)) ?? []
    row.cells.push(cleanCell(isQuoted ? content.replaceAll('""', '"') : content))
    position += all.length
    if (found && found !== separator) {
      rows.push(position < doubtEnd ? { cells: [], isDoubtful: true } : { cells: [] })
    }
    end = found
  } while (end)

  return rows
}

/**
 * Aspas que fecham em outra linha podem ser um endereço ou aspas esquecidas, que juntariam dois
 * clientes. 'whole' é uma coluna só, 'doubtful' também, mas o corretor confere, e 'cut' separa as
 * linhas, também para conferir.
 */
function readQuotes(
  content: string,
  ending: string,
  previous: string[],
  separator: string,
): 'whole' | 'doubtful' | 'cut' {
  if (!/[\r\n]/.test(content) || !content.includes(separator) || !hasPhone(content)) return 'whole'

  const [first = '', ...others] = content.split(/[\r\n]+/)
  const startsWithPhone = hasPhone(first)
  // Sem telefone antes da quebra, a primeira linha ainda não é um cliente que outro possa seguir.
  if (!startsWithPhone && !previous.some(looksLikePhone)) return 'whole'

  // Juntar daria ao primeiro cliente o telefone do segundo, que vem depois das aspas.
  if (ending === separator) return startsWithPhone ? 'cut' : 'doubtful'
  const countCells = (line: string) => line.split(separator).length
  const size = previous.length + countCells(first)
  return others.every((line) => countCells(line) === size) ? 'cut' : 'doubtful'
}

function hasPhone(text: string) {
  return text.split(/[\t;,\r\n]/).some((part) => looksLikePhone(part.trim()))
}

/** Um CEP tem 8 números, como um telefone sem DDD. */
function looksLikePhone(cell: string) {
  return isPhone(cell) && !/^\d{2}\.?\d{3}-?\d{3}$/.test(cell)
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
  const findAll = (pattern: RegExp) =>
    titles.flatMap((title, index) => (pattern.test(title) ? [index] : []))
  const find = (pattern: RegExp) => findAll(pattern)[0] ?? -1

  const titled = findAll(/^(telefone|tel|fone|fixo|celular|cel|whatsapp|whats|zap|phone)\b/)
  const mobile = findAll(/\b(celular|cel|whatsapp|whats|zap)\b/)
  // "Contato" pode ser o nome ou o telefone: só vale quando falta um título mais claro.
  const phones =
    [
      [
        ...titled.filter((at) => mobile.includes(at)),
        ...titled.filter((at) => !mobile.includes(at)),
      ],
      findAll(/^numero\b/),
      findAll(/^contato\b/),
    ].find((group) => group.length > 0) ?? []
  const name =
    [...findAll(/^(nome|cliente|name)\b/), ...findAll(/^contato\b/)].find(
      (at) => !phones.includes(at),
    ) ?? -1
  if (phones.length === 0 || name < 0) return undefined
  return { name, surname: find(/^sobrenome\b/), phones, source: find(/^origem\b/) }
}

function pickColumns(cells: string[], columns: Columns): FoundContact {
  const { name, surname, phones, source } = columns
  const phoneAt = phones.find((at) => cells[at] && !isCpf(cells[at]))
  return {
    name: [cells[name], cells[surname]].filter(Boolean).join(' '),
    phone: cells[phoneAt ?? -1] ?? '',
    source: cells[source] || undefined,
    used: [name, surname, phoneAt, source],
  }
}

function guessContact(cells: string[], cpfAt: number): FoundContact {
  const usable = [...cells.keys()].filter((at) => cells[at] && at !== cpfAt && !isCpf(cells[at]))
  const phones = usable.filter((at) => isPhone(cells[at]!))
  // Um CPF sem pontos também tem 11 números: na dúvida, vale o que parece celular.
  const phoneAt = phones.find((at) => isMobile(cells[at]!)) ?? phones[0]
  if (phoneAt !== undefined) {
    const others = usable.filter((at) => !phones.includes(at))
    // Uma coluna só de números costuma ser a contagem da planilha.
    const nameAt = others.find((at) => /\p{L}/u.test(cells[at]!)) ?? others[0]
    return {
      name: cells[nameAt ?? -1] ?? '',
      phone: cells[phoneAt]!,
      used: [nameAt, phoneAt],
    }
  }

  // "Maria 88 99999-0001" ou "Maria - (88) 99999-0001", tudo na mesma coluna.
  const [firstAt, secondAt] = usable
  const first = cells[firstAt ?? -1] ?? ''
  const [, name = '', phone = ''] =
    (first.length <= maxGuessLength &&
      /^(.*?)[\s:;,\p{Pd}\p{Cf}]*([+(\d][\d\s().\p{Pd}\p{Cf}]{7,})$/u.exec(first)) ||
    []
  if (isPhone(phone)) return { name, phone, used: [firstAt] }
  return { name: first, phone: cells[secondAt ?? -1] ?? '', used: [firstAt, secondAt] }
}

/** Copiado de outros aplicativos, o telefone traz hífens especiais e marcas invisíveis. */
function isPhone(cell: string) {
  return (
    /^[\d\s().+\p{Pd}\p{Cf}]+$/u.test(cell) &&
    countDigits(cell) >= 8 &&
    !/\d{3}\.\d{3}\.\d{3}-\d{2}/.test(cell)
  )
}

function isCpf(cell: string) {
  return /^\d{3}\.\d{3}\.\d{3}-\d{2}$/.test(cell)
}

function isMobile(phone: string) {
  return /^(55|0)?[1-9]{2}(9\d{8}|[6-9]\d{7})$/.test(phone.replace(/\D/g, ''))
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
