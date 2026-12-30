import { Link } from 'react-router'
import { noName } from '../contacts/contacts'
import { formatPhone } from '../contacts/formatPhone'
import { paths } from '../paths'
import { ErrorMessage } from '../ui/ErrorMessage'
import { secondaryButton } from '../ui/styles'
import { BatchForm } from './BatchForm'
import { BatchProgress } from './BatchProgress'
import { useCandidates, useStartBatch, useTemplate, type Candidate } from './reactivation'

/** Clientes antigos que podem ser retomados (RF-012). */
export function OldContactsPage() {
  const ready = useCandidates('Granted')
  const waiting = useCandidates('Unknown')
  // Fica na página, e não no formulário, que some quando todos os clientes entram no lote.
  const start = useStartBatch()
  // Pedida junto com a lista, para já estar pronta quando ele terminar de escolher.
  const template = useTemplate()
  const readyItems = itemsOf(ready)
  const waitingItems = itemsOf(waiting)
  const isEmpty =
    ready.isSuccess && waiting.isSuccess && readyItems.length + waitingItems.length === 0

  return (
    <main className="flex flex-col gap-6 p-4">
      <header>
        <Link
          to={paths.contacts}
          className="inline-flex min-h-11 items-center font-medium text-teal-700 underline"
        >
          Voltar para clientes
        </Link>
        <h1 className="text-2xl font-bold">Clientes antigos</h1>
        <p className="text-stone-600">Quem está há muito tempo sem conversar com você.</p>
      </header>

      <BatchProgress startedId={start.data?.id} />
      {start.error && <ErrorMessage error={start.error} takesFocus />}

      {(ready.isPending || waiting.isPending) && <p role="status">Carregando…</p>}
      {isEmpty && (
        <p role="status" className="py-8 text-center text-stone-600">
          Nenhum cliente antigo para retomar agora.
        </p>
      )}

      {ready.error && <ErrorMessage error={ready.error} onRetry={() => ready.refetch()} />}
      {readyItems.length > 0 && (
        <section aria-labelledby="ready-title" className="flex flex-col gap-3">
          <h2 id="ready-title" className="text-lg font-bold">
            Aceitaram receber mensagens
          </h2>
          <BatchForm
            candidates={readyItems}
            template={template}
            start={start}
            more={<MoreButton list={ready} />}
          />
        </section>
      )}

      {waiting.error && <ErrorMessage error={waiting.error} onRetry={() => waiting.refetch()} />}
      {waitingItems.length > 0 && (
        <section aria-labelledby="waiting-title" className="flex flex-col gap-3">
          <h2 id="waiting-title" className="text-lg font-bold">
            Falta o aceite
          </h2>
          <p>Fale com eles pessoalmente ou por telefone e registre o aceite na ficha.</p>
          <ul className="divide-y divide-stone-200 rounded-lg border border-stone-200 bg-white">
            {waitingItems.map(({ contact, lastTopic }) => (
              <li key={contact.id}>
                <Link
                  to={paths.contact(contact.id)}
                  className="flex min-h-16 flex-col justify-center px-4 py-3"
                >
                  <span className="font-medium wrap-anywhere">{contact.name ?? noName}</span>
                  <span className="text-sm text-stone-600">{formatPhone(contact.phone)}</span>
                  {lastTopic && (
                    <span className="text-sm wrap-anywhere text-stone-600">
                      Procurava: {lastTopic}
                    </span>
                  )}
                </Link>
              </li>
            ))}
          </ul>
          <MoreButton list={waiting} />
        </section>
      )}
    </main>
  )
}

type CandidateList = ReturnType<typeof useCandidates>

function itemsOf(list: CandidateList): Candidate[] {
  return list.data?.pages.flatMap((page) => page.items) ?? []
}

function MoreButton({ list }: { list: CandidateList }) {
  if (!list.hasNextPage) return null

  return (
    <button
      type="button"
      onClick={() => list.fetchNextPage()}
      disabled={list.isFetchingNextPage}
      className={secondaryButton}
    >
      {list.isFetchingNextPage ? 'Carregando…' : 'Mostrar mais'}
    </button>
  )
}
