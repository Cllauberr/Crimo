import { useEffect, useRef, useState, type ChangeEvent, type FormEvent } from 'react'
import { Link } from 'react-router'
import { paths } from '../paths'
import { noName } from '../contacts/contacts'
import { formatCount } from '../reports/formatCount'
import { ErrorMessage } from '../ui/ErrorMessage'
import { input, primaryButton, secondaryButton } from '../ui/styles'
import { TextArea } from '../ui/TextArea'
import { findFailures, maxContacts, mayHaveEntered, useImportContacts } from './imports'
import { parseList, toListText, type ContactList, type ListRow } from './parseList'
import { ListFileError, readListFile } from './readListFile'

type Outcome = {
  created: number
  alreadyExisting: number
  failures: ListRow[]
  /** Frases da API que não dá para ligar a uma linha. */
  otherFailures: string[]
  /** Uma tentativa anterior ficou sem resposta e pode ter gravado a lista. */
  isRepeat: boolean
}

type Step =
  | { name: 'list'; isReturn: boolean }
  | { name: 'check'; list: ContactList }
  | { name: 'done'; outcome: Outcome }

/** Traz a lista de clientes antigos do corretor (RF-020). */
export function ImportPage() {
  const [step, setStep] = useState<Step>({ name: 'list', isReturn: false })
  const [text, setText] = useState('')
  const [toFix, setToFix] = useState<ListRow[]>([])

  function startOver(failures: ListRow[]) {
    setText(failures.length > 0 ? toListText(failures) : '')
    // A numeração passa a ser a do texto novo, que começa pelo cabeçalho.
    setToFix(failures.map((row, index) => ({ ...row, line: index + 2 })))
    setStep({ name: 'list', isReturn: true })
  }

  return (
    <main className="flex flex-col gap-6 p-4">
      <header>
        <Link
          to={paths.contacts}
          className="inline-flex min-h-11 items-center font-medium text-teal-700 underline"
        >
          Voltar para clientes
        </Link>
        <h1 className="text-2xl font-bold">Importar clientes</h1>
      </header>

      {step.name === 'list' && (
        <ListStep
          text={text}
          toFix={toFix}
          isReturn={step.isReturn}
          onChange={setText}
          onCheck={(list) => {
            setToFix([])
            setStep({ name: 'check', list })
          }}
        />
      )}
      {step.name === 'check' && (
        <CheckStep
          list={step.list}
          onBack={() => setStep({ name: 'list', isReturn: true })}
          onDone={(outcome) => setStep({ name: 'done', outcome })}
        />
      )}
      {step.name === 'done' && <DoneStep outcome={step.outcome} onStartOver={startOver} />}
    </main>
  )
}

type ListStepProps = {
  text: string
  toFix: ListRow[]
  /** Veio de outra etapa desta tela, e não de fora. */
  isReturn: boolean
  onChange: (text: string) => void
  onCheck: (list: ContactList) => void
}

function ListStep({ text, toFix, isReturn, onChange, onCheck }: ListStepProps) {
  const [error, setError] = useState<string>()
  const [isReading, setIsReading] = useState(false)
  const field = useRef<HTMLTextAreaElement>(null)
  const isFixing = toFix.length > 0

  function check(content: string) {
    const list = parseList(content)
    const { rows } = list
    if (rows.length === 0) return refuse('Cole a lista ou escolha um arquivo com clientes.')
    if (rows.length > maxContacts) {
      return refuse(
        `A lista tem ${formatCount(rows.length, 'cliente', 'clientes')}, e o limite é ${maxContacts} por vez. Copie até ${maxContacts} linhas da planilha, importe e depois traga as outras.`,
      )
    }
    onCheck(list)
  }

  function refuse(message: string) {
    setError(message)
    field.current?.focus()
  }

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    check(text)
  }

  async function handleFile(event: ChangeEvent<HTMLInputElement>) {
    const { files } = event.target
    const file = files?.[0]
    if (!file) return
    setIsReading(true)

    try {
      const content = await readListFile(file)
      onChange(content)
      check(content)
    } catch (problem) {
      if (!(problem instanceof ListFileError)) throw problem
      refuse(problem.message)
    } finally {
      setIsReading(false)
      // Vazio, o campo aceita o mesmo arquivo de novo, depois de corrigido.
      event.target.value = ''
    }
  }

  return (
    <form onSubmit={handleSubmit} className="flex flex-col gap-5">
      <StepTitle takesFocus={isReturn}>
        {isFixing ? 'Corrija o que não entrou' : 'Traga a lista'}
      </StepTitle>
      {isFixing ? (
        <RowList title="O que corrigir" rows={toFix} />
      ) : (
        <p>
          Copie as linhas da sua planilha e cole abaixo, ou escreva um cliente por linha. Você
          confere tudo antes de gravar.
        </p>
      )}
      <TextArea
        ref={field}
        label="Lista de clientes"
        hint={'Nome e telefone com DDD, como:\nMaria Exemplo; (88) 99999-0001'}
        rows={8}
        autoComplete="off"
        spellCheck={false}
        value={text}
        onChange={(event) => onChange(event.target.value)}
        error={error}
      />
      <div className="flex flex-col gap-1">
        <label htmlFor="import-file" className="font-medium">
          Ou escolha um arquivo CSV
        </label>
        {/* Sem filtro de tipo: no celular, ele deixaria alguns arquivos CSV impossíveis de escolher. */}
        <input
          id="import-file"
          type="file"
          aria-describedby="import-file-note"
          disabled={isReading}
          onChange={handleFile}
          className={`${input} py-2.5`}
        />
        <p id="import-file-note" className="text-sm text-stone-600">
          Ele entra no lugar da lista acima. Serve também o arquivo de “Baixar clientes”.
        </p>
      </div>
      <button type="submit" disabled={isReading} className={primaryButton}>
        {isReading ? 'Lendo o arquivo…' : 'Conferir lista'}
      </button>
    </form>
  )
}

type CheckStepProps = {
  list: ContactList
  onBack: () => void
  onDone: (outcome: Outcome) => void
}

function CheckStep({ list, onBack, onDone }: CheckStepProps) {
  const { rows, unusedColumns } = list
  const save = useImportContacts()
  const isBusy = useRef(false)
  const isRepeat = useRef(false)
  const withProblem = rows.filter((row) => row.problem)
  const ready = rows.filter((row) => !row.problem)

  function handleImport() {
    // O botão só trava no desenho seguinte; dois toques rápidos fariam o pedido duas vezes.
    if (isBusy.current) return
    isBusy.current = true
    // Vai até o que já está marcado, porque quem decide é a API. Só o duvidoso fica: ela o aceitaria.
    const doubtful = rows.filter((row) => row.isDoubtful)
    const sent = rows.filter((row) => !row.isDoubtful)
    save.mutate(sent, {
      onSuccess: (result) => {
        const { failures, otherFailures } = findFailures(sent, result)
        onDone({
          ...result,
          failures: [...doubtful, ...failures].sort((one, other) => one.line - other.line),
          otherFailures,
          isRepeat: isRepeat.current,
        })
      },
      onError: (error) => {
        isBusy.current = false
        if (mayHaveEntered(error)) isRepeat.current = true
      },
    })
  }

  function handleBack() {
    // Voltar esconderia uma importação em andamento, e pareceria que ela foi cancelada.
    if (!isBusy.current) onBack()
  }

  return (
    <div className="flex flex-col gap-5">
      <StepTitle>Confira antes de importar</StepTitle>
      <div className="flex flex-col gap-2">
        <p>
          {formatCount(ready.length, 'cliente pronto', 'clientes prontos')} para importar.
          {withProblem.length > 0 &&
            ` ${formatCount(withProblem.length, 'linha com problema não entra', 'linhas com problema não entram')}: volte para corrigir ou apagar agora, ou deixe para depois.`}
        </p>
        {unusedColumns.length > 0 && (
          <p>Estas colunas da lista não serão importadas: {unusedColumns.join(', ')}.</p>
        )}
        <ul className="list-disc rounded-lg bg-amber-50 p-3 pl-8 text-amber-900">
          <li>
            Eles entram sem aceite: o sistema não começa conversa com eles até você registrar o
            aceite de cada um.
          </li>
          <li>Cada cliente novo ganha uma tarefa sua, 10 por dia a partir de amanhã.</li>
          <li>Quem já tem cadastro fica como está.</li>
          <li>Tire da lista quem pediu para apagar os dados, ou ele volta para o cadastro.</li>
        </ul>
      </div>

      {save.error && (
        <ErrorMessage error={save.error} takesFocus>
          {mayHaveEntered(save.error) && (
            <p className="mt-1 text-sm">
              Não dá para saber se a lista entrou. Pode importar de novo sem medo: quem já entrou
              não é repetido.
            </p>
          )}
        </ErrorMessage>
      )}
      <div className="flex flex-col gap-3">
        {ready.length > 0 && (
          <button
            type="button"
            disabled={save.isPending}
            onClick={handleImport}
            className={primaryButton}
          >
            {save.isPending
              ? 'Importando…'
              : `Importar ${formatCount(ready.length, 'cliente', 'clientes')}`}
          </button>
        )}
        <button
          type="button"
          disabled={save.isPending}
          onClick={handleBack}
          className={secondaryButton}
        >
          Voltar e corrigir a lista
        </button>
        {/* Sempre na página: o leitor de tela só anuncia o que muda dentro de um aviso que já existe. */}
        <p role="status" className="empty:-mt-3">
          {save.isPending && 'Importando a lista. Fique nesta tela até terminar.'}
        </p>
      </div>

      {withProblem.length > 0 && <RowList title="Linhas com problema" rows={withProblem} />}
      {ready.length > 0 && <RowList title="Clientes" rows={ready} />}
    </div>
  )
}

type DoneStepProps = { outcome: Outcome; onStartOver: (failures: ListRow[]) => void }

function DoneStep({ outcome, onStartOver }: DoneStepProps) {
  const { created, alreadyExisting, failures, otherFailures, isRepeat } = outcome
  const failureCount = failures.length + otherFailures.length

  return (
    <div className="flex flex-col gap-5">
      <StepTitle>Resultado da importação</StepTitle>
      <ul className="list-disc rounded-lg bg-teal-50 p-3 pl-8 text-teal-900">
        <li>{formatCount(created, 'cliente novo entrou', 'clientes novos entraram')}.</li>
        {alreadyExisting > 0 && (
          <li>
            {formatCount(
              alreadyExisting,
              'já tinha cadastro ou estava repetido na lista',
              'já tinham cadastro ou estavam repetidos na lista',
            )}
            .{isRepeat && ' Podem ter entrado na tentativa que ficou sem resposta.'}
          </li>
        )}
        {failureCount > 0 && (
          <li>{formatCount(failureCount, 'linha não entrou', 'linhas não entraram')}.</li>
        )}
      </ul>

      <div className="flex flex-col gap-3">
        {failures.length > 0 && (
          <button type="button" onClick={() => onStartOver(failures)} className={primaryButton}>
            Corrigir o que não entrou
          </button>
        )}
        <Link to={paths.contacts} className={failures.length > 0 ? secondaryButton : primaryButton}>
          Ver clientes
        </Link>
        <button type="button" onClick={() => onStartOver([])} className={secondaryButton}>
          Importar outra lista
        </button>
      </div>

      {failures.length > 0 && <RowList title="Linhas que não entraram" rows={failures} />}
      {otherFailures.length > 0 && (
        <section aria-labelledby="other-failures" className="flex flex-col gap-2">
          <h3 id="other-failures" className="font-bold">
            Outros avisos do sistema
          </h3>
          <ul className="list-disc pl-5 text-red-700 wrap-anywhere">
            {otherFailures.map((phrase, index) => (
              <li key={index}>{phrase}</li>
            ))}
          </ul>
        </section>
      )}
    </div>
  )
}

/** A etapa anterior some com o botão que tinha o foco, e o título da nova o recebe. */
function StepTitle({ children, takesFocus = true }: { children: string; takesFocus?: boolean }) {
  const title = useRef<HTMLHeadingElement>(null)

  useEffect(() => {
    if (takesFocus) title.current?.focus()
  }, [takesFocus])

  return (
    <h2 ref={title} tabIndex={-1} className="text-lg font-bold">
      {children}
    </h2>
  )
}

function RowList({ title, rows }: { title: string; rows: ListRow[] }) {
  return (
    <section aria-label={title} className="flex flex-col gap-2">
      <h3 className="font-bold">{title}</h3>
      <ul className="divide-y divide-stone-200 rounded-lg border border-stone-200 bg-white">
        {rows.map(({ line, name, phone, source, problem }) => (
          <li key={line} className="px-4 py-3 wrap-anywhere">
            <span className="block font-medium">{name || noName}</span>
            <span className="block text-sm text-stone-600">
              Linha {line} · {phone || 'Sem telefone'}
              {source && ` · Origem: ${source}`}
            </span>
            {problem && <span className="block text-sm text-red-700">{problem}</span>}
          </li>
        ))}
      </ul>
    </section>
  )
}
