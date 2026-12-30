import { useEffect, useRef } from 'react'
import { useLocation } from 'react-router'
import { conversationHash, messageHash } from '../paths'
import { formatDateTime } from '../ui/dates'
import { ErrorMessage } from '../ui/ErrorMessage'
import { secondaryButton } from '../ui/styles'
import { ConversationControl } from './ConversationControl'
import { MessageForm } from './MessageForm'
import { useMessages, type Conversation, type Message } from './messages'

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

type ConversationSectionProps = { contactId: string; conversation: Conversation }

/** Conversa pelo WhatsApp: histórico, quem responde e a resposta do corretor (RF-001, RF-006, RF-007). */
export function ConversationSection({ contactId, conversation }: ConversationSectionProps) {
  const list = useMessages(contactId)
  const title = useRef<HTMLHeadingElement>(null)
  const { hash, key: visit } = useLocation()
  const search = useRef<{ visit: string; errorUpdateCount: number }>(undefined)
  const endedVisit = useRef<string>(undefined)
  const { windowClosesAt } = conversation
  const box = useRef<HTMLDivElement>(null)
  // A API manda da mais nova para a mais antiga; a leitura é na ordem da conversa.
  const messages = list.data?.pages.flatMap((page) => page.items).reverse() ?? []

  // Quem vem de uma conversa transferida quer ver a conversa, e não o topo da ficha.
  useEffect(() => {
    if (hash !== conversationHash) return
    title.current?.scrollIntoView()
    title.current?.focus({ preventScroll: true })
  }, [hash])

  const { data, hasNextPage, isFetching, errorUpdateCount, fetchNextPage } = list
  // "Ver mensagem", nos fatos: busca as anteriores até achar a mensagem.
  useEffect(() => {
    if (!hash.startsWith(messageHash('')) || endedVisit.current === visit || !data) return
    const message = document.getElementById(hash.slice(1))
    if (message) {
      // A lista se atualiza sozinha; sem isto, cada atualização voltaria para esta mensagem.
      endedVisit.current = visit
      // Enquanto a busca corria, o corretor pode ter começado a escrever.
      if (document.activeElement?.matches('input, textarea, select')) return
      message.scrollIntoView({ block: 'center' })
      message.focus({ preventScroll: true })
    } else if (hasNextPage && !isFetching) {
      // Conta as falhas em vez de olhar o erro, que a atualização automática apaga.
      if (search.current?.visit === visit && search.current.errorUpdateCount < errorUpdateCount) {
        // Falhou: só outro toque tenta de novo. A tela não pode se mexer sozinha depois.
        endedVisit.current = visit
        return
      }
      search.current = { visit, errorUpdateCount }
      void fetchNextPage()
    }
  }, [hash, visit, data, hasNextPage, isFetching, errorUpdateCount, fetchNextPage])

  async function showOlder() {
    await list.fetchNextPage()
    // O botão perde o foco ao ser desativado e pode nem voltar.
    box.current?.focus({ preventScroll: true })
  }

  return (
    <section aria-labelledby="conversation-title" className="flex flex-col gap-3">
      <h2 id="conversation-title" ref={title} tabIndex={-1} className="text-lg font-bold">
        Conversa
      </h2>
      {windowClosesAt && (
        <ConversationControl contactId={contactId} conversation={conversation} title={title} />
      )}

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

      {windowClosesAt &&
        (hasPassed(windowClosesAt) ? (
          <p className="rounded-lg bg-stone-100 p-3">
            Passaram 24 horas da última mensagem do cliente, e o WhatsApp não aceita mais texto
            livre. Você pode escrever de novo quando ele responder.
          </p>
        ) : (
          <MessageForm contactId={contactId} conversation={conversation} />
        ))}
    </section>
  )
}

function hasPassed(date: string) {
  return new Date(date) <= new Date()
}

function MessageItem({
  message: { id, author, type, body, status, sentAt },
}: {
  message: Message
}) {
  const isFromContact = author === 'Contact'
  const media = mediaLabels[type]

  return (
    <li
      id={messageHash(id).slice(1)}
      tabIndex={-1}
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
