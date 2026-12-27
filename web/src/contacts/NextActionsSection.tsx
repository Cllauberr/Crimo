import { useState } from 'react'
import { formatDateTime, toInputs } from '../ui/dates'
import { ErrorMessage } from '../ui/ErrorMessage'
import { secondaryButton } from '../ui/styles'
import { useCreateNextAction, useUpdateNextAction, type Contact, type NextAction } from './contacts'
import { NextActionForm, type NextActionFields } from './NextActionForm'
import { actionLabels } from './nextActionTypes'

type Closing = 'Done' | 'Canceled'
type OpenForm =
  | { kind: 'create' }
  | { kind: 'edit'; action: NextAction }
  /** O cliente ficaria sem próxima ação: a seguinte é criada antes de encerrar esta (RN-002). */
  | { kind: 'replace'; action: NextAction; status: Closing }

type NextActionsSectionProps = { contact: Contact; actions: NextAction[] }

export function NextActionsSection({ contact, actions }: NextActionsSectionProps) {
  const create = useCreateNextAction(contact.id)
  const update = useUpdateNextAction()
  const [openForm, setOpenForm] = useState<OpenForm>()
  const isSaving = create.isPending || update.isPending
  const pending = actions.filter((action) => action.status === 'Pending')
  const closed = actions.filter((action) => action.status !== 'Pending')
  const isActive = contact.stage !== 'Won' && contact.stage !== 'Lost'

  function open(form?: OpenForm) {
    create.reset()
    update.reset()
    setOpenForm(form)
  }

  function close(action: NextAction, status: Closing) {
    if (isActive && pending.length === 1) open({ kind: 'replace', action, status })
    else {
      open()
      update.mutate({ id: action.id, status })
    }
  }

  async function save(form: OpenForm, { type, dueAt, note }: NextActionFields) {
    try {
      if (form.kind === 'edit') {
        await update.mutateAsync({ id: form.action.id, ...onlyChanges(form.action, dueAt, note) })
      } else {
        await create.mutateAsync({ type, dueAt, ...(note && { note }) })
      }
    } catch {
      return // O formulário continua aberto e mostra o erro.
    }
    setOpenForm(undefined)
    if (form.kind === 'replace') update.mutate({ id: form.action.id, status: form.status })
  }

  return (
    <section aria-labelledby="actions-title" className="flex flex-col gap-3">
      <h2 id="actions-title" className="text-lg font-bold">
        Próximas ações
      </h2>

      {pending.length === 0 && <p className="text-stone-600">Nenhuma ação pendente.</p>}
      <ul className="flex flex-col gap-3">
        {pending.map((action) => (
          <li key={action.id} className="rounded-lg border border-stone-200 bg-white p-4">
            <ActionSummary action={action} />
            <div className="mt-2 flex flex-wrap gap-x-4">
              <ActionButton disabled={isSaving} onClick={() => close(action, 'Done')}>
                Concluir
              </ActionButton>
              <ActionButton disabled={isSaving} onClick={() => open({ kind: 'edit', action })}>
                Remarcar
              </ActionButton>
              <ActionButton disabled={isSaving} onClick={() => close(action, 'Canceled')}>
                Cancelar ação
              </ActionButton>
            </div>
          </li>
        ))}
      </ul>

      {!openForm && update.error && <ErrorMessage error={update.error} />}
      {openForm ? (
        <NextActionForm
          key={openForm.kind === 'create' ? 'create' : `${openForm.kind}-${openForm.action.id}`}
          title={formTitle(openForm)}
          action={openForm.kind === 'edit' ? openForm.action : undefined}
          error={create.error ?? update.error}
          isSaving={isSaving}
          onSave={(fields) => save(openForm, fields)}
          onClose={() => open()}
        />
      ) : (
        <button
          type="button"
          disabled={isSaving}
          onClick={() => open({ kind: 'create' })}
          className={secondaryButton}
        >
          Nova ação
        </button>
      )}

      {closed.length > 0 && (
        <details>
          <summary className="min-h-11 content-center font-medium">
            Encerradas ({closed.length})
          </summary>
          <ul className="flex flex-col gap-3">
            {closed.map((action) => (
              <li key={action.id} className="border-l-4 border-stone-300 pl-3">
                <p className="text-sm font-medium">
                  {action.status === 'Done' ? 'Concluída' : 'Cancelada'}
                </p>
                <ActionSummary action={action} />
              </li>
            ))}
          </ul>
        </details>
      )}
    </section>
  )
}

function ActionSummary({ action }: { action: NextAction }) {
  const isOverdue =
    action.status === 'Pending' && toInputs(action.dueAt).date < toInputs(new Date()).date

  return (
    <>
      <p className="font-medium wrap-anywhere">{action.note ?? actionLabels[action.type]}</p>
      <p className="text-sm text-stone-600">
        {action.note && `${actionLabels[action.type]} · `}
        {formatDateTime(action.dueAt)}
        {isOverdue && <strong className="text-red-700"> · Atrasada</strong>}
      </p>
    </>
  )
}

type ActionButtonProps = { children: string; disabled: boolean; onClick: () => void }

function ActionButton(props: ActionButtonProps) {
  return (
    <button
      type="button"
      {...props}
      className="min-h-11 font-medium text-teal-700 underline disabled:opacity-60"
    />
  )
}

function formTitle(form: OpenForm) {
  if (form.kind === 'create') return 'Nova ação'
  if (form.kind === 'edit') return 'Remarcar ação'
  return form.status === 'Done'
    ? 'Antes de concluir, defina a próxima ação'
    : 'Antes de cancelar, defina a próxima ação'
}

/** A API recusa data passada; por isso a de uma ação atrasada só vai quando muda. */
function onlyChanges(action: NextAction, dueAt: string, note: string) {
  const { date, time } = toInputs(action.dueAt)
  const chosen = toInputs(dueAt)
  return {
    ...((chosen.date !== date || chosen.time !== time) && { dueAt }),
    ...(note !== (action.note ?? '') && { note }),
  }
}
