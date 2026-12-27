import { useState, type FormEvent } from 'react'
import { describeError } from '../api/client'
import { ErrorMessage } from '../ui/ErrorMessage'
import { Field } from '../ui/Field'
import { Select } from '../ui/Select'
import { primaryButton } from '../ui/styles'
import { useChangeStage, type Contact } from './contacts'
import { stageLabels, stages, type Stage } from './stages'

export function StageSection({ contact }: { contact: Contact }) {
  const change = useChangeStage(contact.id)
  const [stage, setStage] = useState(contact.stage)
  const [lostReason, setLostReason] = useState(contact.lostReason ?? '')
  const isLost = stage === 'Lost'
  const hasChanged =
    stage !== contact.stage || (isLost && lostReason.trim() !== (contact.lostReason ?? ''))

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    change.mutate(isLost ? { stage, lostReason } : { stage })
  }

  return (
    <section aria-labelledby="stage-title" className="flex flex-col gap-3">
      <h2 id="stage-title" className="text-lg font-bold">
        Etapa
      </h2>
      <form onSubmit={handleSubmit} className="flex flex-col gap-3">
        <Select
          label="Etapa do cliente"
          value={stage}
          onChange={(event) => setStage(event.target.value as Stage)}
        >
          {stages.map((name) => (
            <option key={name} value={name}>
              {stageLabels[name]}
            </option>
          ))}
        </Select>
        {isLost && (
          <Field
            label="Motivo da perda"
            value={lostReason}
            onChange={(event) => setLostReason(event.target.value)}
            required
            maxLength={200}
            error={change.error ? describeError(change.error).fields.lostReason?.[0] : undefined}
          />
        )}
        {change.error && <ErrorMessage error={change.error} />}
        {hasChanged && (
          <button type="submit" disabled={change.isPending} className={primaryButton}>
            {change.isPending ? 'Salvando…' : 'Salvar etapa'}
          </button>
        )}
      </form>
    </section>
  )
}
