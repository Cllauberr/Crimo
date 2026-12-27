import { useEffect, useRef, type FormEvent } from 'react'
import { describeError } from '../api/client'
import { fromInputs, toInputs } from '../ui/dates'
import { ErrorMessage } from '../ui/ErrorMessage'
import { Field } from '../ui/Field'
import { Select } from '../ui/Select'
import { primaryButton, secondaryButton } from '../ui/styles'
import type { NextAction } from './contacts'
import { actionLabels, type ActionType } from './nextActionTypes'

export type NextActionFields = { type: ActionType; dueAt: string; note: string }

type NextActionFormProps = {
  title: string
  /** Quem recusou mensagens só aceita tarefa do corretor (RN-005). */
  types: ActionType[]
  action?: NextAction
  error: Error | null
  isSaving: boolean
  onSave: (fields: NextActionFields) => void
  onClose: () => void
}

export function NextActionForm({
  title,
  types,
  action,
  error,
  isSaving,
  onSave,
  onClose,
}: NextActionFormProps) {
  const heading = useRef<HTMLHeadingElement>(null)

  // Sem isto, o formulário poderia abrir fora da tela, e o leitor de tela não o anunciaria.
  useEffect(() => {
    heading.current?.focus({ preventScroll: true })
    heading.current?.scrollIntoView({ block: 'start' })
  }, [])

  const due = action ? toInputs(action.dueAt) : { date: '', time: '09:00' }

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const form = new FormData(event.currentTarget)
    onSave({
      type: action?.type ?? (String(form.get('type')) as ActionType),
      dueAt: fromInputs(String(form.get('date')), String(form.get('time'))),
      note: String(form.get('note')).trim(),
    })
  }

  return (
    <form aria-label={title} onSubmit={handleSubmit} className="flex flex-col gap-4">
      <h3 ref={heading} tabIndex={-1} className="scroll-mt-4 font-medium">
        {title}
      </h3>
      {!action && (
        <Select label="Tipo" name="type" defaultValue="BrokerTask">
          {types.map((type) => (
            <option key={type} value={type}>
              {actionLabels[type]}
            </option>
          ))}
        </Select>
      )}
      <Field
        label="Data"
        name="date"
        type="date"
        required
        defaultValue={due.date}
        error={error ? describeError(error).fields.dueAt?.[0] : undefined}
      />
      <Field label="Hora" name="time" type="time" required defaultValue={due.time} />
      <Field
        label="Observação"
        name="note"
        autoComplete="off"
        maxLength={500}
        defaultValue={action?.note ?? ''}
      />
      {error && <ErrorMessage error={error} takesFocus />}
      <button type="submit" disabled={isSaving} className={primaryButton}>
        {isSaving ? 'Salvando…' : 'Salvar ação'}
      </button>
      <button type="button" onClick={onClose} disabled={isSaving} className={secondaryButton}>
        Voltar
      </button>
    </form>
  )
}
