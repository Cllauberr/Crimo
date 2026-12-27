import { useEffect, useRef, type ReactNode } from 'react'
import { describeError } from '../api/client'
import { secondaryButton } from './styles'

type ErrorMessageProps = {
  error: Error
  onRetry?: () => void
  /** Em formulário: o botão desativado durante o envio perde o foco, e o aviso o recebe. */
  takesFocus?: boolean
  children?: ReactNode
}

export function ErrorMessage({ error, onRetry, takesFocus, children }: ErrorMessageProps) {
  const { title, detail } = describeError(error)
  const alert = useRef<HTMLDivElement>(null)

  useEffect(() => {
    if (takesFocus) alert.current?.focus()
  }, [error, takesFocus])

  return (
    <div className="flex flex-col gap-3">
      <div
        ref={alert}
        role="alert"
        tabIndex={takesFocus ? -1 : undefined}
        className="rounded-lg bg-red-50 p-3 text-red-800"
      >
        <p className="font-medium">{title}</p>
        {detail && <p className="mt-1 text-sm">{detail}</p>}
        {children}
      </div>
      {onRetry && (
        <button type="button" onClick={onRetry} className={secondaryButton}>
          Tentar de novo
        </button>
      )}
    </div>
  )
}
