import { useNavigate } from 'react-router'
import { ApiError } from '../api/client'
import { paths } from '../paths'
import { ContactForm, type ContactFields } from './ContactForm'
import { useCreateContact } from './contacts'

export function NewContactPage() {
  const navigate = useNavigate()
  const save = useCreateContact()

  function handleSave({ source, ...required }: ContactFields) {
    save.mutate(source.trim() ? { ...required, source } : required, {
      onSuccess: () => navigate(paths.contacts),
      onError: (error) => {
        // Telefone repetido abre o cadastro que já existe, em vez de duplicar (RF-014).
        if (error instanceof ApiError && error.contactId) {
          navigate(paths.contact(error.contactId), {
            replace: true,
            state: { alreadyRegistered: true },
          })
        }
      },
    })
  }

  return (
    <main className="flex flex-col gap-6 p-4">
      <h1 className="text-2xl font-bold">Novo cliente</h1>
      <ContactForm
        cancelTo={paths.contacts}
        error={save.error}
        isSaving={save.isPending}
        onSave={handleSave}
      />
    </main>
  )
}
