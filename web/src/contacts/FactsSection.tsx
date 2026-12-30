import { useEffect, useRef, useState, type FormEvent } from 'react'
import { Link } from 'react-router'
import { describeError } from '../api/client'
import { messageHash } from '../paths'
import { ErrorMessage } from '../ui/ErrorMessage'
import { Field } from '../ui/Field'
import { primaryButton, secondaryButton } from '../ui/styles'
import { useCorrectFact, type Fact } from './contacts'
import { factKinds, factLabels } from './factKinds'

const statusLabels: Record<Fact['status'], string> = {
  Declared: 'Dito pelo cliente',
  Confirmed: 'Confirmado por você',
  Conflict: 'O cliente disse outra coisa depois. Qual vale?',
  Superseded: 'O cliente disse outra coisa enquanto você escrevia. Ao salvar, vale o seu valor.',
}
const action = 'flex min-h-11 items-center font-medium text-teal-700 underline disabled:opacity-60'

type FactsSectionProps = { contactId: string; facts: Fact[] }

/** O que se sabe do cliente, com a mensagem de origem e a correção do corretor (RF-004, RF-016). */
export function FactsSection({ contactId, facts }: FactsSectionProps) {
  const correct = useCorrectFact(contactId)
  const [editing, setEditing] = useState<Fact>()
  const title = useRef<HTMLHeadingElement>(null)
  // Trocado com o formulário aberto: continua na lista, para não perder o que foi digitado.
  const wasReplaced = editing && !facts.some((fact) => fact.id === editing.id)
  const listed: Fact[] = wasReplaced ? [...facts, { ...editing, status: 'Superseded' }] : facts
  const sorted = listed.toSorted((a, b) => factKinds.indexOf(a.kind) - factKinds.indexOf(b.kind))
  const failedId = correct.error ? correct.variables?.id : undefined

  function open(fact?: Fact) {
    correct.reset()
    setEditing(fact)
    // O formulário some, e o foco não pode sumir com ele.
    if (!fact) title.current?.focus()
  }

  function save(fact: Fact, value: string) {
    const current =
      fact.status === 'Superseded'
        ? facts.find((other) => other.kind === fact.kind && other.status !== 'Conflict')
        : undefined
    correct.mutate({ id: (current ?? fact).id, value }, { onSuccess: () => open() })
  }

  return (
    <section aria-labelledby="facts-title" className="flex flex-col gap-3">
      <h2 id="facts-title" ref={title} tabIndex={-1} className="text-lg font-bold">
        O que já sabemos
      </h2>

      {/* Trocado em outro aparelho ou pela conversa: o fato saiu da lista, mas o aviso fica. */}
      {correct.error && !editing && !facts.some((fact) => fact.id === failedId) && (
        <ErrorMessage error={correct.error} />
      )}
      {sorted.length === 0 && (
        <p className="text-stone-600">
          Nada ainda. O que o cliente contar na conversa aparece aqui.
        </p>
      )}
      {sorted.length > 0 && (
        <ul className="divide-y divide-stone-200 rounded-lg border border-stone-200 bg-white">
          {sorted.map((fact) => (
            <li key={fact.id} className="flex flex-col gap-1 p-4">
              <p className="text-sm text-stone-600">{factLabels[fact.kind]}</p>
              <p className="font-medium wrap-anywhere">{fact.value}</p>
              <p
                className={`text-sm ${fact.status === 'Conflict' ? 'font-medium text-amber-900' : 'text-stone-600'}`}
              >
                {statusLabels[fact.status]}
              </p>
              {editing?.id === fact.id ? (
                <FactForm
                  fact={fact}
                  error={correct.error}
                  isSaving={correct.isPending}
                  onSave={(value) => save(fact, value)}
                  onClose={() => open()}
                />
              ) : (
                <>
                  {failedId === fact.id && correct.error && <ErrorMessage error={correct.error} />}
                  <div className="flex flex-wrap gap-x-4">
                    {(fact.status !== 'Confirmed' || hasConflict(fact, facts)) && (
                      <button
                        type="button"
                        aria-label={`${confirmLabel(fact)}: ${describe(fact)}`}
                        disabled={correct.isPending}
                        onClick={() => save(fact, fact.value)}
                        className={action}
                      >
                        {confirmLabel(fact)}
                      </button>
                    )}
                    <button
                      type="button"
                      aria-label={`Corrigir: ${describe(fact)}`}
                      disabled={correct.isPending}
                      onClick={() => open(fact)}
                      className={action}
                    >
                      Corrigir
                    </button>
                    {fact.sourceMessageId && (
                      <Link
                        to={messageHash(fact.sourceMessageId)}
                        aria-label={`Ver mensagem: ${describe(fact)}`}
                        className={action}
                      >
                        Ver mensagem
                      </Link>
                    )}
                  </div>
                </>
              )}
            </li>
          ))}
        </ul>
      )}
    </section>
  )
}

function confirmLabel({ status }: Fact) {
  return status === 'Declared' ? 'Confirmar' : 'Vale este'
}

function hasConflict({ kind }: Fact, facts: Fact[]) {
  return facts.some((other) => other.kind === kind && other.status === 'Conflict')
}

/** Com vários botões iguais na tela, o leitor de tela precisa dizer de qual dado se trata. */
function describe({ kind, value }: Fact) {
  return `${factLabels[kind]}: ${value}`
}

type FactFormProps = {
  fact: Fact
  error: Error | null
  isSaving: boolean
  onSave: (value: string) => void
  onClose: () => void
}

function FactForm({ fact, error, isSaving, onSave, onClose }: FactFormProps) {
  const field = useRef<HTMLInputElement>(null)

  useEffect(() => field.current?.focus(), [])

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    onSave(String(new FormData(event.currentTarget).get('value')))
  }

  return (
    <form
      aria-label={`Corrigir ${factLabels[fact.kind]}`}
      onSubmit={handleSubmit}
      className="flex flex-col gap-4 pt-2"
    >
      <Field
        ref={field}
        label="Valor certo"
        name="value"
        defaultValue={fact.value}
        autoComplete="off"
        required
        maxLength={500}
        error={error ? describeError(error).fields.value?.[0] : undefined}
      />
      {error && <ErrorMessage error={error} takesFocus />}
      <button type="submit" disabled={isSaving} className={primaryButton}>
        {isSaving ? 'Salvando…' : 'Salvar'}
      </button>
      <button type="button" onClick={onClose} disabled={isSaving} className={secondaryButton}>
        Voltar
      </button>
    </form>
  )
}
