import type { RefObject } from 'react'
import { useAiSettings } from '../today/aiSettings'
import { ErrorMessage } from '../ui/ErrorMessage'
import { secondaryButton } from '../ui/styles'
import { useChangeControl, type Conversation } from './messages'

type ConversationControlProps = {
  contactId: string
  conversation: Conversation
  /** Recebe o foco quando o botão usado some. */
  title: RefObject<HTMLHeadingElement | null>
}

/** Mostra quem responde e deixa assumir ou devolver (RF-007). */
export function ConversationControl({ contactId, conversation, title }: ConversationControlProps) {
  const change = useChangeControl(contactId)
  const settings = useAiSettings()
  const { control, openHandoff } = conversation
  const isAiOff = settings.data?.isEnabled === false

  const changeTo = (next: 'Ai' | 'Broker') =>
    change.mutate({ control: next }, { onSuccess: () => title.current?.focus() })

  return (
    <div className="flex flex-col gap-3">
      <div role="status">
        {control === 'Ai' && !isAiOff && <p>A IA responde este cliente.</p>}
        {control === 'Broker' && <p>Você responde este cliente. A IA fica em silêncio.</p>}
        {control === 'WaitingBroker' && (
          <div className="rounded-lg bg-amber-50 p-3 text-amber-900">
            <p className="font-medium">Esta conversa espera você.</p>
            {openHandoff && <p className="wrap-anywhere">{openHandoff.summary}</p>}
          </div>
        )}
        {isAiOff && <p>A IA está desligada para todos os clientes. Ligue em Hoje.</p>}
      </div>
      <div className="flex flex-wrap gap-3">
        {control !== 'Broker' && (
          <button
            type="button"
            onClick={() => changeTo('Broker')}
            disabled={change.isPending}
            className={secondaryButton}
          >
            Assumir conversa
          </button>
        )}
        {control !== 'Ai' && (
          <button
            type="button"
            onClick={() => changeTo('Ai')}
            disabled={change.isPending}
            className={secondaryButton}
          >
            Devolver à IA
          </button>
        )}
      </div>
      {change.error && <ErrorMessage error={change.error} takesFocus />}
    </div>
  )
}
