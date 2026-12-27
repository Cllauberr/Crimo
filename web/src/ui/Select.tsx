import { useId, type ComponentProps } from 'react'
import { input } from './styles'

type SelectProps = Omit<ComponentProps<'select'>, 'id' | 'className'> & { label: string }

export function Select({ label, children, ...selectProps }: SelectProps) {
  const id = useId()

  return (
    <div className="flex flex-col gap-1">
      <label htmlFor={id} className="font-medium">
        {label}
      </label>
      <select {...selectProps} id={id} className={input}>
        {children}
      </select>
    </div>
  )
}
