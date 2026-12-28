import { expect, test } from 'vitest'
import { parseList, toListText } from './parseList'

const contactsOf = (text: string) => parseList(text).map(({ name, phone }) => [name, phone])

test.each([
  ['tabulação, como na cópia da planilha', 'Maria\t88999990001\r\nJoão\t88999990002\r\n'],
  ['ponto e vírgula', 'Maria;88999990001\nJoão;88999990002'],
  ['vírgula', 'Maria,88999990001\nJoão, 88999990002'],
  ['aspas', '"Maria";"88999990001"\r\n"João" ; "88999990002"\r\n'],
  ['quebra de linha antiga', 'Maria;88999990001\rJoão;88999990002'],
  ['só espaço ou traço', 'Maria 88999990001\nJoão - 88999990002'],
  ['separadores misturados', 'Maria;88999990001\nJoão, 88999990002'],
  ['telefone antes do nome', '88999990001;Maria\n88999990002;João'],
  ['contagem na primeira coluna', '1;Maria;88999990001\n2;João;88999990002'],
])('entende lista com %s', (_, text) => {
  expect(contactsOf(text)).toEqual([
    ['Maria', '88999990001'],
    ['João', '88999990002'],
  ])
})

test('o cabeçalho diz qual coluna é qual, em qualquer ordem', () => {
  expect(
    parseList('Código;WhatsApp;Nome do cliente;ORIGEM\n12345678;88999990001;Maria;Feira'),
  ).toEqual([{ line: 2, name: 'Maria', phone: '88999990001', source: 'Feira', problem: undefined }])
  expect(contactsOf('Contato;Número\nMaria;88999990001')).toEqual([['Maria', '88999990001']])
  expect(contactsOf('Nome;Contato\nMaria;88999990001')).toEqual([['Maria', '88999990001']])
})

test('o primeiro cliente não é confundido com um cabeçalho', () => {
  expect(contactsOf('Celina;Telma\nMaria;88999990001')).toHaveLength(2)
  expect(contactsOf('Cliente Celular;88999990001')).toEqual([['Cliente Celular', '88999990001']])
})

test('a posição conta o cabeçalho e as linhas vazias, como na planilha', () => {
  const rows = parseList('Nome\tTelefone\n\nMaria\t88999990001\n\t\n  \nJoão\t88999990002\n\n')
  expect(rows.map(({ line, name }) => [line, name])).toEqual([
    [3, 'Maria'],
    [6, 'João'],
  ])
})

test('lê o arquivo que o próprio sistema exporta', () => {
  const text =
    '"Nome";"Telefone";"Origem";"Etapa"\r\n' +
    '"Maria ""Bia""; a prima";"(88) 99999-0001";"Indicação";"Novo"\r\n' +
    `"'=Ana";"'+351912345678";"'@loja";"Novo"\r\n` +
    '"";"(88) 99999-0003";"WhatsApp";"Novo"\r\n'
  expect(parseList(text)).toEqual([
    { line: 2, name: 'Maria "Bia"; a prima', phone: '(88) 99999-0001', source: 'Indicação' },
    { line: 3, name: '=Ana', phone: '+351912345678', source: '@loja' },
    { line: 4, name: '', phone: '(88) 99999-0003', source: 'WhatsApp', problem: 'Informe o nome.' },
  ])
})

test('separador e quebra de linha entre aspas ficam na mesma coluna', () => {
  expect(contactsOf('"Silva, Maria",88999990001\n"João\nda Silva",88999990002')).toEqual([
    ['Silva, Maria', '88999990001'],
    ['João da Silva', '88999990002'],
  ])
})

test('aspas soltas não engolem as linhas seguintes', () => {
  expect(contactsOf('"Zé da Silva\t88999990001\n"Bia" Souza\t88999990002')).toEqual([
    ['"Zé da Silva', '88999990001'],
    ['"Bia" Souza', '88999990002'],
  ])
})

test('marca só o que a API recusaria com certeza', () => {
  const problems = (text: string) => parseList(text).map(({ problem }) => problem)
  expect(problems('Nome;Telefone\n;88999990001\nMaria;\nJoão;99999-0002')).toEqual([
    'Informe o nome.',
    'Informe o telefone.',
    'Informe o telefone com DDD.',
  ])
  // Número curto de outro país, celular sem o nono dígito, marcas invisíveis e hífen especial.
  expect(
    problems('A;+6831234567\nB;(88) 9999-0001\nC;\u202A+55 88 99999\u20110001\u202C\nD;0'),
  ).toEqual([undefined, undefined, undefined, 'Informe o telefone com DDD.'])
})

test('as linhas a corrigir voltam iguais', () => {
  const rows = parseList('Nome;Telefone;Origem\n"Ana ""Bia""; prima";999;Feira\nJosé, o pai;;')
  expect(parseList(toListText(rows))).toEqual(rows)
})

test('texto vazio não tem clientes', () => {
  expect(parseList('')).toEqual([])
  expect(parseList(' \r\n;;\n')).toEqual([])
  expect(parseList('Nome;Telefone')).toEqual([])
})

test('500 linhas são lidas sem travar a tela', () => {
  const line = `"Cliente Exemplo";"(88) 99999-0001";"${'texto '.repeat(200)}"`
  const start = performance.now()
  expect(parseList(Array(500).fill(line).join('\n'))).toHaveLength(500)
  parseList(`"${'a '.repeat(100_000)}`)
  expect(performance.now() - start).toBeLessThan(2000)
})
