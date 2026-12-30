import { useEffect, useRef } from 'react'
import { Link } from 'react-router'
import { noName } from '../contacts/contacts'
import { paths } from '../paths'
import { formatDateTime } from '../ui/dates'
import { ErrorMessage } from '../ui/ErrorMessage'
import { useLatestBatch, type Batch } from './reactivation'

const statusTexts: Record<Batch['status'], string> = {
  Sending: 'Envio em andamento.',
  Finished: 'Envio terminado.',
  Interrupted: 'O envio parou, porque clientes pediram para não receber mensagens.',
}

type BatchProgressProps = {
  /** Lote que acabou de ser iniciado aqui: o formulário some, e o foco vem para cá. */
  startedId?: string
}

/** Como está o último lote iniciado. */
export function BatchProgress({ startedId }: BatchProgressProps) {
  const { data: batch, error, refetch } = useLatestBatch()

  const title = useRef<HTMLHeadingElement>(null)
  const hasJustStarted = startedId !== undefined && batch?.id === startedId

  useEffect(() => {
    if (hasJustStarted) title.current?.focus()
  }, [hasJustStarted])

  if (!batch) return error && <ErrorMessage error={error} onRetry={() => refetch()} />

  const sent = batch.items.filter((item) => item.status === 'Sent')
  const notSent = batch.items.filter((item) => item.status === 'NotSent')

  return (
    <section
      aria-labelledby="batch-title"
      className={`flex flex-col gap-2 rounded-lg border p-3 ${batch.status === 'Interrupted' ? 'border-amber-300 bg-amber-50' : 'border-stone-200 bg-white'}`}
    >
      <h2 id="batch-title" ref={title} tabIndex={-1} className="text-lg font-bold">
        Último envio
      </h2>
      <p className="text-sm text-stone-600">Iniciado em {formatDateTime(batch.createdAt)}</p>
      <p role="status">
        {statusTexts[batch.status]} Mensagens enviadas: {sent.length} de {batch.items.length}.
      </p>
      {notSent.length > 0 && (
        <>
          <h3 className="font-medium">Não receberam</h3>
          <ul className="flex flex-col">
            {notSent.map(({ contact, reason }) => (
              <li key={contact.id}>
                <Link
                  to={paths.contact(contact.id)}
                  className="flex min-h-11 flex-col justify-center py-1 wrap-anywhere"
                >
                  <span className="font-medium text-teal-700 underline">
                    {contact.name ?? noName}
                  </span>
                  <span className="text-sm text-stone-600">{reason}</span>
                </Link>
              </li>
            ))}
          </ul>
        </>
      )}
    </section>
  )
}
