import { type FormEvent } from 'react'
import { Link } from 'react-router'
import { ApiError, describeError } from '../api/client'
import { paths } from '../paths'
import { ErrorMessage } from '../ui/ErrorMessage'
import { Field } from '../ui/Field'
import { primaryButton, secondaryButton } from '../ui/styles'
import type { Contact } from './contacts'
import { formatPhone } from './formatPhone'

export type ContactFields = { name: string; phone: string; source: string }

type ContactFormProps = {
  contact?: Contact
  cancelTo: string
  error: Error | null
  isSaving: boolean
  onSave: (fields: ContactFields) => void
}

export function ContactForm({ contact, cancelTo, error, isSaving, onSave }: ContactFormProps) {
  const fields = error ? describeError(error).fields : {}
  const existingId = error instanceof ApiError ? error.contactId : undefined

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const form = new FormData(event.currentTarget)
    onSave({
      name: String(form.get('name')),
      phone: String(form.get('phone')),
      source: String(form.get('source')),
    })
  }

  return (
    <form onSubmit={handleSubmit} className="flex flex-col gap-5">
      <Field
        label="Nome"
        name="name"
        autoComplete="off"
        required
        maxLength={200}
        defaultValue={contact?.name ?? ''}
        error={fields.name?.[0]}
      />
      <Field
        label="Telefone"
        name="phone"
        type="tel"
        autoComplete="off"
        required={!contact || contact.phone !== null}
        hint="Com DDD, como (88) 99999-0001"
        defaultValue={contact?.phone ? formatPhone(contact.phone) : ''}
        error={fields.phone?.[0]}
      />
      <Field
        label="Origem"
        name="source"
        autoComplete="off"
        required={Boolean(contact)}
        maxLength={100}
        hint={`De onde veio o contato, como indicação ou Instagram.${contact ? '' : ' Pode ficar em branco.'}`}
        defaultValue={contact?.source}
        error={fields.source?.[0]}
      />

      {error && (
        <ErrorMessage error={error} takesFocus>
          {existingId && (
            <Link
              to={paths.contact(existingId)}
              className="mt-2 inline-block font-medium underline"
            >
              Abrir esse cadastro
            </Link>
          )}
        </ErrorMessage>
      )}

      <div className="flex flex-col gap-3">
        <button type="submit" disabled={isSaving} className={primaryButton}>
          {isSaving ? 'Salvando…' : 'Salvar'}
        </button>
        <Link to={cancelTo} className={secondaryButton}>
          Cancelar
        </Link>
      </div>
    </form>
  )
}
