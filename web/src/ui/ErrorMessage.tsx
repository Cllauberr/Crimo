import { type ReactNode } from 'react'
import { describeError } from '../api/client'
import { secondaryButton } from './styles'

type ErrorMessageProps = { error: Error; onRetry?: () => void; children?: ReactNode }

export function ErrorMessage({ error, onRetry, children }: ErrorMessageProps) {
  const { title, detail } = describeError(error)

  return (
    <div className="flex flex-col gap-3">
      <div role="alert" className="rounded-lg bg-red-50 p-3 text-red-800">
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
