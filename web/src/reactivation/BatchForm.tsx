import { useEffect, useLayoutEffect, useRef, useState, type ReactNode } from 'react'
import { Link } from 'react-router'
import { noName } from '../contacts/contacts'
import { formatPhone } from '../contacts/formatPhone'
import { paths } from '../paths'
import { Checkbox } from '../ui/Checkbox'
import { ErrorMessage } from '../ui/ErrorMessage'
import { primaryButton, secondaryButton } from '../ui/styles'
import { maxBatchSize, type Candidate, type StartBatch, type Template } from './reactivation'

/** Por quanto tempo "Enviar" ignora os toques quando surge depois de "Tentar de novo" (Hipótese), em milissegundos. */
const settleTime = 800

type BatchFormProps = {
  candidates: Candidate[]
  template: Template
  start: StartBatch
  /** Botão que traz o resto da lista. */
  more: ReactNode
}

/** O corretor escolhe os clientes, confere e só então envia. */
export function BatchForm({ candidates, template, start, more }: BatchFormProps) {
  const [marked, setMarked] = useState<string[]>([])
  const [isConfirming, setIsConfirming] = useState(false)
  /** Quantas vezes a escolha inteira saiu da lista durante a confirmação. */
  const [lostChoices, setLostChoices] = useState(0)
  const review = useRef<HTMLButtonElement>(null)
  const instructions = useRef<HTMLParagraphElement>(null)
  const isSending = useRef(false)
  // A lista pode mudar com a tela aberta: quem saiu dela ou não pode mais receber deixa de contar.
  const chosen = candidates
    .filter(({ contact, canSend }) => canSend && marked.includes(contact.id))
    .map(({ contact }) => contact.id)
  const isFull = chosen.length >= maxBatchSize
  // Durante o envio a lista também esvazia, mas aí o foco vai para o andamento.
  if (isConfirming && chosen.length === 0 && !start.isPending) {
    setIsConfirming(false)
    setLostChoices(lostChoices + 1)
  }

  useEffect(() => {
    if (lostChoices > 0) instructions.current?.focus()
  }, [lostChoices])

  function toggle(id: string) {
    setMarked(chosen.includes(id) ? chosen.filter((other) => other !== id) : [...chosen, id])
  }

  function send(templateBody: string) {
    // Dois toques no mesmo instante: o segundo seria recusado e diria que ninguém recebeu.
    if (isSending.current) return
    isSending.current = true
    start.mutate(
      { contactIds: chosen, templateBody },
      {
        onSettled: () => {
          isSending.current = false
          setIsConfirming(false)
        },
      },
    )
  }

  function close() {
    setIsConfirming(false)
    // O aviso some, e o foco não pode sumir com ele.
    window.setTimeout(() => review.current?.focus())
  }

  return (
    <>
      <p ref={instructions} tabIndex={-1}>
        Escolha até {maxBatchSize} clientes por vez.
      </p>
      <ul className="divide-y divide-stone-200 rounded-lg border border-stone-200 bg-white">
        {candidates.map(({ contact, lastTopic, canSend, obstacle }) => {
          const name = contact.name ?? noName
          const isChosen = chosen.includes(contact.id)
          return (
            <li key={contact.id} className="flex items-start justify-between gap-3 px-4 py-3">
              <div className="min-w-0 wrap-anywhere">
                <Checkbox
                  label={name}
                  hint={[
                    formatPhone(contact.phone),
                    lastTopic && `Procurava: ${lastTopic}`,
                    obstacle && `Não pode receber agora: ${obstacle}`,
                  ]
                    .filter(Boolean)
                    .join('\n')}
                  checked={isChosen}
                  disabled={!canSend || isConfirming || (isFull && !isChosen)}
                  onChange={() => toggle(contact.id)}
                />
              </div>
              <Link
                to={paths.contact(contact.id)}
                aria-label={`Ver ficha de ${name}`}
                className="flex min-h-11 shrink-0 items-center font-medium text-teal-700 underline"
              >
                Ver ficha
              </Link>
            </li>
          )
        })}
      </ul>
      {more}

      {isConfirming && chosen.length > 0 ? (
        <Confirmation
          count={chosen.length}
          template={template}
          isSending={start.isPending}
          onSend={send}
          onClose={close}
        />
      ) : (
        <button
          ref={review}
          type="button"
          // Só abre com a resposta: chegando depois, o texto trocaria durante a leitura e tiraria os botões do lugar.
          disabled={chosen.length === 0 || template.isFetching}
          onClick={() => {
            start.reset()
            setIsConfirming(true)
          }}
          className={primaryButton}
        >
          {chosen.length === 0
            ? 'Escolha os clientes'
            : template.isFetching
              ? 'Carregando a mensagem…'
              : `Retomar ${countContacts(chosen.length)}${isFull ? ' (limite)' : ''}`}
        </button>
      )}
    </>
  )
}

type ConfirmationProps = {
  count: number
  template: Template
  isSending: boolean
  onSend: (templateBody: string) => void
  onClose: () => void
}

function Confirmation({ count, template, isSending, onSend, onClose }: ConfirmationProps) {
  const heading = useRef<HTMLHeadingElement>(null)

  useEffect(() => heading.current?.focus(), [])

  // Se a última consulta falhou, o texto guardado pode não ser mais o do envio.
  const body = template.error ? undefined : template.data?.body

  // "Enviar" pode surgir onde estava "Tentar de novo", e o segundo toque enviaria sem leitura.
  const hasRetried = useRef(false)
  const shownAt = useRef(-Infinity)
  useLayoutEffect(() => {
    if (hasRetried.current) shownAt.current = performance.now()
  }, [body])

  function handleSend() {
    if (body === undefined || performance.now() - shownAt.current < settleTime) return
    onSend(body)
  }

  function retry() {
    // O botão some durante a consulta, e o foco não pode sumir com ele.
    heading.current?.focus()
    hasRetried.current = true
    void template.refetch()
  }

  return (
    <div
      role="group"
      aria-labelledby="confirmation-title"
      className="flex flex-col gap-3 rounded-lg border border-stone-300 bg-white p-4"
    >
      <h3 id="confirmation-title" ref={heading} tabIndex={-1} className="font-medium">
        Enviar mensagem para {countContacts(count)}?
      </h3>
      {body !== undefined && (
        <>
          <p>{count === 1 ? 'O cliente vai receber:' : 'Cada cliente vai receber:'}</p>
          <blockquote className="rounded-lg bg-stone-100 p-3 wrap-anywhere whitespace-pre-wrap">
            {body}
          </blockquote>
          <p>Sai uma mensagem por minuto, das 8h às 20h, e quem responder conversa com a IA.</p>
          <button type="button" disabled={isSending} onClick={handleSend} className={primaryButton}>
            {isSending ? 'Enviando…' : 'Enviar'}
          </button>
        </>
      )}
      {template.isPending && <p role="status">Carregando a mensagem…</p>}
      {template.error && (
        <ErrorMessage error={template.error} onRetry={retry}>
          <p className="mt-1 text-sm">
            Sem mostrar a mensagem que os clientes vão receber, o envio não é liberado.
          </p>
        </ErrorMessage>
      )}
      <button type="button" disabled={isSending} onClick={onClose} className={secondaryButton}>
        Voltar
      </button>
    </div>
  )
}

function countContacts(count: number) {
  return count === 1 ? '1 cliente' : `${count} clientes`
}
