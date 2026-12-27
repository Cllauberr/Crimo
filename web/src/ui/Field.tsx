import { useId, type ComponentProps, type ReactNode } from 'react'
import { FieldNote } from './FieldNote'
import { input } from './styles'

type FieldProps = Omit<ComponentProps<'input'>, 'id' | 'className'> & {
  label: string
  hint?: string
  error?: string
  /** Botão ao lado do nome do campo. */
  action?: ReactNode
}

export function Field({ label, hint, error, action, ...inputProps }: FieldProps) {
  const id = useId()
  const hasNote = Boolean(error ?? hint)

  return (
    <div className="flex flex-col gap-1">
      <div className="flex items-center justify-between">
        <label htmlFor={id} className="font-medium">
          {label}
        </label>
        {action}
      </div>
      <input
        {...inputProps}
        id={id}
        aria-invalid={error ? true : undefined}
        aria-describedby={hasNote ? `${id}-note` : undefined}
        className={input}
      />
      <FieldNote id={`${id}-note`} hint={hint} error={error} />
    </div>
  )
}
