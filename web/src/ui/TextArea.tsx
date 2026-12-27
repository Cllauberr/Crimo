import { useId, type ComponentProps } from 'react'
import { FieldNote } from './FieldNote'
import { input } from './styles'

type TextAreaProps = Omit<ComponentProps<'textarea'>, 'id' | 'className'> & {
  label: string
  hint?: string
  error?: string
}

export function TextArea({ label, hint, error, ...textAreaProps }: TextAreaProps) {
  const id = useId()
  const hasNote = Boolean(error ?? hint)

  return (
    <div className="flex flex-col gap-1">
      <label htmlFor={id} className="font-medium">
        {label}
      </label>
      <textarea
        rows={4}
        {...textAreaProps}
        id={id}
        aria-invalid={error ? true : undefined}
        aria-describedby={hasNote ? `${id}-note` : undefined}
        className={`${input} py-3`}
      />
      <FieldNote id={`${id}-note`} hint={hint} error={error} />
    </div>
  )
}
