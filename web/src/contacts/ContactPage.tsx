import { useLocation, useNavigate, useParams } from 'react-router'
import { ErrorMessage } from '../ui/ErrorMessage'
import { ContactForm, type ContactFields } from './ContactForm'
import { useContact, useUpdateContact, type Contact } from './contacts'
import { formatPhone } from './formatPhone'

/** Por enquanto só edita o cadastro; histórico, etapa e próxima ação chegam com a ficha. */
export function ContactPage() {
  const contactId = useParams().contactId!
  // A chave recomeça a tela ao passar de um cliente para outro.
  return <EditContact key={contactId} contactId={contactId} />
}

function EditContact({ contactId }: { contactId: string }) {
  const navigate = useNavigate()
  const contact = useContact(contactId)
  const save = useUpdateContact(contactId)
  const state = useLocation().state as { alreadyRegistered?: boolean } | null

  return (
    <main className="flex flex-col gap-6 p-4">
      <h1 className="text-2xl font-bold">Editar cliente</h1>
      {state?.alreadyRegistered && (
        <p role="status" className="rounded-lg bg-amber-50 p-3 text-amber-900">
          Este telefone já estava cadastrado. Nada foi duplicado: este é o cadastro atual.
        </p>
      )}
      {contact.isPending && <p role="status">Carregando…</p>}
      {contact.data ? (
        <ContactForm
          contact={contact.data}
          error={save.error}
          isSaving={save.isPending}
          onSave={(fields) =>
            save.mutate(onlyChanges(contact.data, fields), {
              onSuccess: () => navigate('/clientes'),
            })
          }
        />
      ) : (
        contact.error && <ErrorMessage error={contact.error} onRetry={() => contact.refetch()} />
      )}
    </main>
  )
}

/** Enviar só o que mudou evita desfazer uma correção feita em outro aparelho. */
function onlyChanges(contact: Contact, fields: ContactFields): Partial<ContactFields> {
  return {
    ...(fields.name !== contact.name && { name: fields.name }),
    ...(fields.phone !== formatPhone(contact.phone) && { phone: fields.phone }),
    ...(fields.source !== contact.source && { source: fields.source }),
  }
}
