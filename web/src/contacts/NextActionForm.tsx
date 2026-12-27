import { type FormEvent } from 'react'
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
  action?: NextAction
  error: Error | null
  isSaving: boolean
  onSave: (fields: NextActionFields) => void
  onClose: () => void
}

export function NextActionForm({
  title,
  action,
  error,
  isSaving,
  onSave,
  onClose,
}: NextActionFormProps) {
  const due = action ? toInputs(action.dueAt) : { date: '', time: '09:00' }

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const form = new FormData(event.currentTarget)
    onSave({
      type: String(form.get('type')) as ActionType,
      dueAt: fromInputs(String(form.get('date')), String(form.get('time'))),
      note: String(form.get('note')).trim(),
    })
  }

  return (
    <form
      aria-label={title}
      onSubmit={handleSubmit}
      className="flex flex-col gap-4 rounded-lg border border-stone-300 bg-white p-4"
    >
      <p className="font-medium">{title}</p>
      {!action && (
        <Select label="Tipo" name="type" defaultValue="BrokerTask">
          {Object.entries(actionLabels).map(([type, label]) => (
            <option key={type} value={type}>
              {label}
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
      {error && <ErrorMessage error={error} />}
      <button type="submit" disabled={isSaving} className={primaryButton}>
        {isSaving ? 'Salvando…' : 'Salvar ação'}
      </button>
      <button type="button" onClick={onClose} disabled={isSaving} className={secondaryButton}>
        Voltar
      </button>
    </form>
  )
}
