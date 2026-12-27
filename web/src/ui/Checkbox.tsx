import { useId, type ComponentProps } from 'react'
import { FieldNote } from './FieldNote'

type CheckboxProps = Omit<ComponentProps<'input'>, 'id' | 'className' | 'type'> & {
  label: string
  hint: string
}

export function Checkbox({ label, hint, ...inputProps }: CheckboxProps) {
  const id = useId()

  return (
    <div>
      <label className="flex min-h-11 items-center gap-3 font-medium">
        <input
          {...inputProps}
          type="checkbox"
          aria-describedby={id}
          className="size-6 shrink-0 accent-teal-700"
        />
        {label}
      </label>
      <FieldNote id={id} hint={hint} />
    </div>
  )
}
