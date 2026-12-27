import { useRef } from 'react'
import { formatDateTime } from '../ui/dates'
import { ErrorMessage } from '../ui/ErrorMessage'
import { secondaryButton } from '../ui/styles'
import { useMessages, type Message } from './messages'

const authorLabels: Record<Message['author'], string> = {
  Contact: 'Cliente',
  Ai: 'IA',
  Broker: 'Você',
}
/** O que mostrar acima da legenda. Texto e modelo já se explicam pelo conteúdo. */
const mediaLabels: Partial<Record<Message['type'], string>> = {
  Audio: 'Áudio',
  Image: 'Imagem',
  Video: 'Vídeo',
  Document: 'Documento',
  Unsupported: 'Mensagem de um tipo que o sistema não mostra',
}
const statusLabels: Record<Message['status'], string> = {
  Received: 'Recebida',
  Queued: 'Enviando',
  Sent: 'Enviada',
  Delivered: 'Entregue',
  Read: 'Lida',
  Failed: 'Não enviada',
}

/** Histórico da conversa pelo WhatsApp (RF-001, RF-016). */
export function ConversationSection({ contactId }: { contactId: string }) {
  const list = useMessages(contactId)
  const box = useRef<HTMLDivElement>(null)
  // A API manda da mais nova para a mais antiga; a leitura é na ordem da conversa.
  const messages = list.data?.pages.flatMap((page) => page.items).reverse() ?? []

  async function showOlder() {
    await list.fetchNextPage()
    // O botão perde o foco ao ser desativado e pode nem voltar.
    box.current?.focus({ preventScroll: true })
  }

  return (
    <section aria-labelledby="conversation-title" className="flex flex-col gap-3">
      <h2 id="conversation-title" className="text-lg font-bold">
        Conversa
      </h2>

      {list.isPending && <p role="status">Carregando…</p>}
      {list.error && <ErrorMessage error={list.error} onRetry={() => list.refetch()} />}
      {list.isSuccess && messages.length === 0 && (
        <p className="text-stone-600">Nenhuma mensagem ainda.</p>
      )}

      {messages.length > 0 && (
        // A ordem invertida abre a caixa na última mensagem e mantém a posição ao receber as antigas.
        // Sem desligar a âncora, o navegador seguiria o botão e pularia para o topo.
        <div
          ref={box}
          role="group"
          aria-label="Mensagens"
          tabIndex={0}
          className="flex max-h-[60vh] flex-col-reverse [overflow-anchor:none] overflow-y-auto rounded-lg border border-stone-200 bg-stone-100 p-3"
        >
          <div className="flex flex-col gap-3">
            {list.hasNextPage && (
              <button
                type="button"
                onClick={() => void showOlder()}
                disabled={list.isFetchingNextPage}
                className={secondaryButton}
              >
                {list.isFetchingNextPage ? 'Carregando…' : 'Mostrar anteriores'}
              </button>
            )}
            <ol className="flex flex-col gap-3">
              {messages.map((message) => (
                <MessageItem key={message.id} message={message} />
              ))}
            </ol>
          </div>
        </div>
      )}
    </section>
  )
}

function MessageItem({ message: { author, type, body, status, sentAt } }: { message: Message }) {
  const isFromContact = author === 'Contact'
  const media = mediaLabels[type]

  return (
    <li
      className={`max-w-[85%] rounded-lg border border-stone-200 p-3 ${isFromContact ? 'self-start bg-white' : 'self-end bg-teal-50'}`}
    >
      <p className="text-sm font-medium">{authorLabels[author]}</p>
      {media && <p className="text-stone-700 italic">{media}</p>}
      {body && <p className="wrap-anywhere whitespace-pre-wrap">{body}</p>}
      <p className="mt-1 text-sm text-stone-600">
        {formatDateTime(sentAt)}
        {!isFromContact && (
          <span className={status === 'Failed' ? 'font-bold text-red-700' : undefined}>
            {' · '}
            {statusLabels[status]}
          </span>
        )}
      </p>
    </li>
  )
}
