import { Link, useLocation, useParams } from 'react-router'
import { paths } from '../paths'
import { ErrorMessage } from '../ui/ErrorMessage'
import { ConsentSection } from './ConsentSection'
import { noName, useContactDetail } from './contacts'
import { ConversationSection } from './ConversationSection'
import { EraseSection } from './EraseSection'
import { FactsSection } from './FactsSection'
import { formatPhone } from './formatPhone'
import { NextActionsSection } from './NextActionsSection'
import { StageSection } from './StageSection'

/** Ficha do cliente (RF-016). */
export function ContactPage() {
  const contactId = useParams().contactId!
  const detail = useContactDetail(contactId)
  const state = useLocation().state as { alreadyRegistered?: boolean } | null

  if (detail.isPending) {
    return (
      <p role="status" className="p-4">
        Carregando…
      </p>
    )
  }

  if (!detail.data) {
    return (
      <main className="p-4">
        <ErrorMessage error={detail.error} onRetry={() => detail.refetch()} />
      </main>
    )
  }

  const { contact, conversation, facts, nextActions } = detail.data

  return (
    <main key={contactId} className="flex flex-col gap-8 p-4">
      <header className="flex flex-col gap-2">
        {state?.alreadyRegistered && (
          <p role="status" className="rounded-lg bg-amber-50 p-3 text-amber-900">
            Este telefone já estava cadastrado. Nada foi duplicado: este é o cadastro atual.
          </p>
        )}
        <div className="flex items-start justify-between gap-4">
          <h1 className="min-w-0 text-2xl font-bold wrap-anywhere">{contact.name ?? noName}</h1>
          <Link
            to={paths.editContact(contact.id)}
            className="flex min-h-11 items-center px-2 font-medium text-teal-700 underline"
          >
            Editar
          </Link>
        </div>
        <p>
          {contact.phone ? (
            <a href={`tel:${contact.phone}`} className="font-medium text-teal-700 underline">
              {formatPhone(contact.phone)}
            </a>
          ) : (
            formatPhone(contact.phone)
          )}
        </p>
        <p className="text-stone-600 wrap-anywhere">Origem: {contact.source}</p>
      </header>

      <StageSection contact={contact} />
      <ConsentSection contact={contact} />
      <NextActionsSection contact={contact} actions={nextActions} />
      <FactsSection contactId={contact.id} facts={facts} />
      <ConversationSection contactId={contact.id} conversation={conversation} />
      <EraseSection contactId={contact.id} />
    </main>
  )
}
