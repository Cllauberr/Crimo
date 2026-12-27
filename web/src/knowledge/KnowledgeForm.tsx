import type { FormEvent, ReactNode } from 'react'
import { Link } from 'react-router'
import { ErrorMessage } from '../ui/ErrorMessage'
import { primaryButton, secondaryButton } from '../ui/styles'

type KnowledgeFormProps = {
  cancelTo: string
  error: Error | null
  isSaving: boolean
  onSubmit: (form: HTMLFormElement) => void
  children: ReactNode
}

export function KnowledgeForm({
  cancelTo,
  error,
  isSaving,
  onSubmit,
  children,
}: KnowledgeFormProps) {
  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    onSubmit(event.currentTarget)
  }

  return (
    <form onSubmit={handleSubmit} className="flex flex-col gap-5">
      {children}
      {error && <ErrorMessage error={error} takesFocus />}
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
