import { describe, expect, test } from 'vitest'
import { parseList, toListText } from './parseList'

const rowsOf = (text: string) => parseList(text).rows
const contactsOf = (text: string) => rowsOf(text).map(({ name, phone }) => [name, phone])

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
    rowsOf('Código;WhatsApp;Nome do cliente;ORIGEM\n12345678;88999990001;Maria;Feira'),
  ).toEqual([{ line: 2, name: 'Maria', phone: '88999990001', source: 'Feira', problem: undefined }])
  expect(contactsOf('Contato;Número\nMaria;88999990001')).toEqual([['Maria', '88999990001']])
  expect(contactsOf('Nome;Contato\nMaria;88999990001')).toEqual([['Maria', '88999990001']])
})

test('o primeiro cliente não é confundido com um cabeçalho', () => {
  expect(contactsOf('Celina;Telma\nMaria;88999990001')).toHaveLength(2)
  expect(contactsOf('Cliente Celular;88999990001')).toEqual([['Cliente Celular', '88999990001']])
})

test('a posição conta o cabeçalho e as linhas vazias, como na planilha', () => {
  const rows = rowsOf('Nome\tTelefone\n\nMaria\t88999990001\n\t\n  \nJoão\t88999990002\n\n')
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
  expect(rowsOf(text)).toEqual([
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
  const problems = (text: string) => rowsOf(text).map(({ problem }) => problem)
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
  const rows = rowsOf('Nome;Telefone;Origem\n"Ana ""Bia""; prima";999;Feira\nJosé, o pai;;')
  expect(rowsOf(toListText(rows))).toEqual(rows)
})

test('texto vazio não tem clientes', () => {
  expect(rowsOf('')).toEqual([])
  expect(rowsOf(' \r\n;;\n')).toEqual([])
  expect(rowsOf('Nome;Telefone')).toEqual([])
})

test('500 linhas são lidas sem travar a tela', () => {
  const line = `"Cliente Exemplo";"(88) 99999-0001";"${'texto '.repeat(200)}"`
  const start = performance.now()
  expect(rowsOf(Array(500).fill(line).join('\n'))).toHaveLength(500)
  rowsOf(`"${'a '.repeat(100_000)}`)
  expect(performance.now() - start).toBeLessThan(2000)
})

test('prefere celular ou WhatsApp, e usa o outro telefone quando ele está vazio', () => {
  const text = 'Nome;Telefone fixo;Telefone celular\nMaria;8833330001;88999990001\nJoão;8833330002;'
  expect(contactsOf(text)).toEqual([
    ['Maria', '88999990001'],
    ['João', '8833330002'],
  ])
  expect(parseList(text).unusedColumns).toEqual(['Telefone fixo'])
  expect(contactsOf('Nome;Fixo;WhatsApp\nMaria;8833330001;88999990001')).toEqual([
    ['Maria', '88999990001'],
  ])
})

test('junta o sobrenome e diz quais colunas com conteúdo ficaram de fora', () => {
  const list = parseList(
    'Nome;Sobrenome;Telefone;Bairro;Vazia;\nMaria;Exemplo;88999990001;Centro;;x',
  )
  expect(list.rows[0]!.name).toBe('Maria Exemplo')
  expect(list.unusedColumns).toEqual(['Bairro', 'coluna 6'])
  // Sem cabeçalho, só a posição diz qual é.
  expect(parseList('Maria;Exemplo;88999990001;88999990002').unusedColumns).toEqual([
    'coluna 2',
    'coluna 4',
  ])
  expect(parseList('Maria;88999990001').unusedColumns).toEqual([])
})

test('CPF não vira telefone', () => {
  // "119..." com pontos passaria na API como um celular de São Paulo.
  expect(contactsOf('Maria;119.456.789-01;88999990001\nJoão;119.456.789-01')).toEqual([
    ['Maria', '88999990001'],
    ['João', ''],
  ])
  expect(contactsOf('Maria 119.456.789-01')).toEqual([['Maria 119.456.789-01', '']])
  expect(contactsOf('Nome;Telefone\nMaria;119.456.789-01')).toEqual([['Maria', '']])
  // Sem um título de telefone conhecido, a coluna de CPF ainda é reconhecida.
  expect(contactsOf('Nome;CPF;Ligar para\nMaria;11945678901;88999990001')[1]).toEqual([
    'Maria',
    '88999990001',
  ])
  // Sem pontos nem cabeçalho, vale o que parece celular.
  expect(contactsOf('Maria;12345678901;8899990001')).toEqual([['Maria', '8899990001']])
  expect(contactsOf('Maria;12345678901')).toEqual([['Maria', '12345678901']])
})

test('aspas que só fecham em outra linha não juntam dois clientes', () => {
  expect(contactsOf('"Zé;88999990001\nAna";88999990002\nBia;88999990003')).toEqual([
    ['"Zé', '88999990001'],
    ['Ana"', '88999990002'],
    ['Bia', '88999990003'],
  ])
  expect(contactsOf('Zé;88999990001;"casa\nAna;88999990002;lote"')).toHaveLength(2)
})

describe.each([
  ['vírgula', ','],
  ['ponto e vírgula', ';'],
  ['tabulação', '\t'],
])('coluna com várias linhas, separada por %s', (_, separator) => {
  // "|" marca o separador, também dentro das aspas.
  const read = (text: string) =>
    rowsOf(text.replaceAll('|', separator)).map(({ name, phone, isDoubtful }) =>
      isDoubtful ? [name, phone, 'conferir'] : [name, phone],
    )

  test.each([
    ['sem cabeçalho', ''],
    ['com cabeçalho', 'Nome|Endereço|Telefone\n'],
  ])('endereço no meio fica inteiro, %s', (_, header) => {
    const after = '\nJoão|Centro|88999990002'
    for (const address of [
      'Rua A| 10\n63700-000',
      'Rua A| 10\r\n63.700-000',
      'Rua A| 10\nCentro| 63700000',
      'Rua A\nCrateús',
    ]) {
      expect(read(`${header}Maria|"${address}"|88999990001${after}`)).toEqual([
        ['Maria', '88999990001'],
        ['João', '88999990002'],
      ])
    }
  })

  test.each([
    ['sem cabeçalho', ''],
    ['com cabeçalho', 'Nome|Telefone|Endereço\n'],
  ])('endereço no fim não cria cliente falso pronto, %s', (_, header) => {
    const after = '\nJoão|88999990002|Centro'
    expect(read(`${header}Maria|88999990001|"Rua A| 10\n63700-000"${after}`)).toEqual([
      ['Maria', '88999990001'],
      ['João', '88999990002'],
    ])
    // Igual a um cliente depois de aspas esquecidas: separa, mas nenhum fica pronto.
    for (const street of ['Rua A', 'Rua A| 10']) {
      expect(
        read(`${header}Maria|88999990001|"${street}\nCrateús| 88999990009| recado"${after}`),
      ).toEqual([
        ['Maria', '88999990001', 'conferir'],
        ['Crateús', '88999990009', 'conferir'],
        ['João', '88999990002'],
      ])
    }
  })

  test.each([
    ['sem cabeçalho', ''],
    ['com cabeçalho', 'Nome|Endereço|Telefone\n'],
  ])('telefone entre as aspas nunca deixa um cliente pronto com o do outro, %s', (_, header) => {
    for (const middle of [
      'Ana|Rua B|88999990002',
      'Ana|Rua B|99999-0002',
      'Ana|Rua B|9999-0002',
      'Ana|Rua B|+683 12345',
      'Ana (88) 99999-0002',
      'Ana / tel. 88 99999-0002 / recado',
    ]) {
      const rows = read(
        `${header}Zé|"Rua A\n${middle}\nBia|Rua C"|88999990003\nCaio|Rua D|88999990004`,
      )
      expect(rows.map(([name, , state]) => [name!.slice(0, 3).trim(), state])).toEqual([
        ['Zé', 'conferir'],
        ['Ana', 'conferir'],
        ['Bia', 'conferir'],
        ['Cai', undefined],
      ])
    }
    expect(read(`${header}Maria|"Rua A| 10\nCrateús| 88999990009| recado"|88999990001`)).toEqual([
      ['Maria', expect.any(String), 'conferir'],
      ['Crateús', expect.any(String), 'conferir'],
    ])
  })

  test('aspas esquecidas separam os clientes, e só as linhas delas ficam para conferir', () => {
    const [ana, bia, caio] = ['Ana|88999990002', 'Bia|88999990003', 'Caio|88999990004']
    expect(read(`"Zé|88999990001\n${ana}\nBia"|88999990003\n${caio}`)).toEqual([
      ['"Zé', '88999990001', 'conferir'],
      ['Ana', '88999990002', 'conferir'],
      ['Bia"', '88999990003', 'conferir'],
      ['Caio', '88999990004'],
    ])
    expect(read(`Zé|88999990001|"casa\n${ana}|lote"\n${bia}|casa`)).toEqual([
      ['Zé', '88999990001', 'conferir'],
      ['Ana', '88999990002', 'conferir'],
      ['Bia', '88999990003'],
    ])
    // O telefone de Ana não pode ir para Zé.
    expect(read(`Zé|"Rua A| 10|88999990001\nAna|Rua B"|88999990002`)).toEqual([
      ['Zé', '88999990001', 'conferir'],
      ['Ana', '88999990002', 'conferir'],
    ])
    // Na última linha, elas não fecham e não alcançam ninguém.
    expect(read(`${ana}|casa\n${bia}|"lote`)).toEqual([
      ['Ana', '88999990002'],
      ['Bia', '88999990003'],
    ])
  })
})

test('a linha duvidosa diz o que conferir e, corrigida, volta pronta', () => {
  const [row] = rowsOf('Maria,88999990001,"Rua A, 10\nCrateús, 88999990009, recado"')
  expect(row!.problem).toMatch(
    /^Pode ser um pedaço de endereço .* tire as aspas, se houver\. Se não for, apague a linha\.$/,
  )
  expect(rowsOf(toListText([row!]))).toEqual([{ line: 2, name: 'Maria', phone: '88999990001' }])
})

test('muitos endereços de várias linhas não travam a tela', () => {
  const people = (address: string) =>
    Array.from({ length: 5000 }, (_, i) => `Cliente ${i},8899999${1000 + i},"${address}"`)
  const start = performance.now()
  expect(rowsOf(people('Rua A, 10\n63700-000').join('\n'))).toHaveLength(5000)
  expect(rowsOf(people('Rua A\nCrateús, 88999990009, x').join('\n'))).toHaveLength(10_000)
  expect(rowsOf(`Zé,88999990001,"casa\n${'Ana,88999990002,x\n'.repeat(5000)}"`)).not.toEqual([])
  expect(performance.now() - start).toBeLessThan(2000)
})

test('uma coluna enorme não trava a tela', () => {
  const start = performance.now()
  expect(rowsOf('88999990001 '.repeat(40_000))).toHaveLength(1)
  expect(rowsOf(`Maria ${'88999990001'.repeat(40_000)}x`)).toHaveLength(1)
  expect(performance.now() - start).toBeLessThan(1000)
})
