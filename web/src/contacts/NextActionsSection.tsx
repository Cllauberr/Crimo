import { useEffect, useRef, useState } from 'react'
import { ApiError } from '../api/client'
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
  const [focusRequest, setFocusRequest] = useState<{ actionId?: string }>()
  const title = useRef<HTMLHeadingElement>(null)
  const isBusy = useRef(false)
  const isSaving = create.isPending || update.isPending
  const pending = actions.filter((action) => action.status === 'Pending')
  const formActionId = openForm && openForm.kind !== 'create' ? openForm.action.id : undefined
  // Encerrada em outro aparelho com o formulário aberto: continua na lista e na mesma posição, para
  // o formulário não sair da tela nem perder o que foi digitado.
  const listed = actions
    .filter((action) => action.status === 'Pending' || action.id === formActionId)
    .sort((a, b) => Date.parse(a.dueAt) - Date.parse(b.dueAt) || (a.id < b.id ? -1 : 1))
  const closed = actions.filter((action) => !listed.includes(action))
  const hasRefused = contact.consent === 'Revoked'
  // Venda concluída, cliente perdido e quem recusou mensagens podem ficar sem próxima ação (RN-002).
  const isActive = contact.stage !== 'Won' && contact.stage !== 'Lost' && !hasRefused

  // O botão tocado some depois de cada operação. O foco vai para a ação ou, se ela saiu, para o título.
  useEffect(() => {
    if (!focusRequest) return
    const item = focusRequest.actionId && document.getElementById(focusRequest.actionId)
    ;(item || title.current)?.focus()
  }, [focusRequest])

  function open(form: OpenForm) {
    create.reset()
    update.reset()
    setOpenForm(form)
  }

  function leave(actionId?: string) {
    create.reset()
    update.reset()
    setOpenForm(undefined)
    setFocusRequest({ actionId })
  }

  /** O botão só trava no desenho seguinte; dois toques rápidos fariam o pedido duas vezes. */
  async function once(operation: () => Promise<void>) {
    if (isBusy.current) return
    isBusy.current = true
    try {
      await operation()
    } finally {
      isBusy.current = false
    }
  }

  function close(action: NextAction, status: Closing) {
    if (isActive && pending.length === 1) open({ kind: 'replace', action, status })
    else {
      setOpenForm(undefined)
      void once(() => finish(action, status))
    }
  }

  async function finish(action: NextAction, status: Closing, isReplacing = false) {
    try {
      await update.mutateAsync({ id: action.id, status })
      setFocusRequest({})
    } catch (error) {
      // Na troca, a próxima já existe; se outro aparelho encerrou a atual, está tudo feito.
      if (isReplacing && error instanceof ApiError && error.status === 409) leave()
      else setFocusRequest({ actionId: action.id }) // O erro aparece na própria ação.
    }
  }

  async function save(form: OpenForm, { type, dueAt, note }: NextActionFields) {
    const stillPending = pending.some((action) => action.id === formActionId)
    try {
      if (form.kind === 'edit' && stillPending) {
        await update.mutateAsync({ id: form.action.id, ...onlyChanges(form.action, dueAt, note) })
      } else {
        await create.mutateAsync({ type, dueAt, ...(note && { note }) })
      }
    } catch {
      return // O formulário continua aberto e mostra o erro.
    }
    if (form.kind === 'replace' && stillPending) {
      setOpenForm(undefined)
      await finish(form.action, form.status, true)
    } else leave(form.kind === 'edit' && stillPending ? form.action.id : undefined)
  }

  const failedId = !openForm && update.error ? update.variables?.id : undefined
  const form = openForm && (
    <NextActionForm
      title={formTitle(openForm)}
      types={hasRefused ? ['BrokerTask'] : ['BrokerTask', 'FollowUp']}
      action={openForm.kind === 'edit' ? openForm.action : undefined}
      error={create.error ?? update.error}
      isSaving={isSaving}
      onSave={(fields) => void once(() => save(openForm, fields))}
      onClose={() => leave(openForm.kind === 'create' ? undefined : openForm.action.id)}
    />
  )

  return (
    <section aria-labelledby="actions-title" className="flex flex-col gap-3">
      <h2 id="actions-title" ref={title} tabIndex={-1} className="text-lg font-bold">
        Próximas ações
      </h2>

      {update.error && failedId && !pending.some((action) => action.id === failedId) && (
        <ErrorMessage error={update.error} />
      )}
      {pending.length === 0 && <p className="text-stone-600">Nenhuma ação pendente.</p>}
      <ul className="flex flex-col gap-3">
        {listed.map((action) => (
          <li
            key={action.id}
            id={action.id}
            tabIndex={-1}
            className="flex flex-col gap-2 rounded-lg border border-stone-200 bg-white p-4"
          >
            <ActionSummary action={action} />
            {action.status !== 'Pending' && (
              <p role="status" className="text-sm font-medium">
                Encerrada em outro aparelho. Salvar cria uma nova ação.
              </p>
            )}
            {update.error && failedId === action.id && <ErrorMessage error={update.error} />}
            {formActionId === action.id ? (
              form
            ) : (
              <div className="flex flex-wrap gap-x-4">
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
            )}
          </li>
        ))}
      </ul>

      {form && !formActionId && (
        <div className="rounded-lg border border-stone-300 bg-white p-4">{form}</div>
      )}
      {!openForm && (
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
