/** Texto de um campo. Tabulação e quebra de página vêm de planilha ou Word, e a API não as aceita. */
export function textOf(form: FormData, name: string) {
  return String(form.get(name))
    .replace(/\t/g, ' ')
    .replace(/[\v\f]/g, '\n')
    .trim()
}
