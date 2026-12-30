import { useNavigate, useParams } from 'react-router'
import { paths } from '../paths'
import { ErrorMessage } from '../ui/ErrorMessage'
import { ContactForm, type ContactFields } from './ContactForm'
import { useContactForEdit, useUpdateContact, type Contact } from './contacts'
import { formatPhone } from './formatPhone'

export function EditContactPage() {
  const contactId = useParams().contactId!
  // A chave recomeça a tela ao passar de um cliente para outro.
  return <EditContact key={contactId} contactId={contactId} />
}

function EditContact({ contactId }: { contactId: string }) {
  const navigate = useNavigate()
  const contact = useContactForEdit(contactId)
  const save = useUpdateContact(contactId)
  const contactPage = paths.contact(contactId)

  return (
    <main className="flex flex-col gap-6 p-4">
      <h1 className="text-2xl font-bold">Editar cliente</h1>
      {contact.isPending && <p role="status">Carregando…</p>}
      {contact.data ? (
        <ContactForm
          contact={contact.data}
          cancelTo={contactPage}
          error={save.error}
          isSaving={save.isPending}
          onSave={(fields) =>
            save.mutate(onlyChanges(contact.data, fields), {
              onSuccess: () => navigate(contactPage, { replace: true }),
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
  const phone = contact.phone ? formatPhone(contact.phone) : ''
  return {
    ...(fields.name !== contact.name && { name: fields.name }),
    ...(fields.phone !== phone && { phone: fields.phone }),
    ...(fields.source !== contact.source && { source: fields.source }),
  }
}
