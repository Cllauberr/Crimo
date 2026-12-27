import { useRef, useState, type FormEvent } from 'react'
import { describeError } from '../api/client'
import { ErrorMessage } from '../ui/ErrorMessage'
import { primaryButton } from '../ui/styles'
import { TextArea } from '../ui/TextArea'
import { useSendMessage, type Conversation } from './messages'

type MessageFormProps = { contactId: string; conversation: Conversation }

/** Resposta do corretor (RF-006). */
export function MessageForm({ contactId, conversation }: MessageFormProps) {
  const send = useSendMessage(contactId)
  const [body, setBody] = useState('')
  const field = useRef<HTMLTextAreaElement>(null)
  const isBusy = useRef(false)

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    // O botão só trava no desenho seguinte; dois toques rápidos enviariam a mensagem duas vezes.
    if (isBusy.current) return
    isBusy.current = true
    send.mutate(
      { body },
      {
        onSuccess: () => {
          setBody('')
          field.current?.focus()
        },
        onSettled: () => {
          isBusy.current = false
        },
      },
    )
  }

  return (
    <form onSubmit={handleSubmit} className="flex flex-col gap-3">
      <TextArea
        ref={field}
        label="Sua mensagem"
        hint={conversation.control === 'Broker' ? undefined : 'Ao enviar, você assume a conversa.'}
        error={send.error ? describeError(send.error).fields.body?.[0] : undefined}
        value={body}
        onChange={(event) => setBody(event.target.value)}
        readOnly={send.isPending}
        required
        maxLength={4096}
        rows={3}
      />
      {send.error && <ErrorMessage error={send.error} takesFocus />}
      <button type="submit" disabled={send.isPending} className={primaryButton}>
        {send.isPending ? 'Enviando…' : 'Enviar'}
      </button>
    </form>
  )
}
