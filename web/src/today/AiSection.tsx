import { ErrorMessage } from '../ui/ErrorMessage'
import { secondaryButton } from '../ui/styles'
import { useAiSettings, useUpdateAiSettings } from './aiSettings'

/** Liga e desliga a IA inteira (RF-007). */
export function AiSection() {
  const settings = useAiSettings()
  const update = useUpdateAiSettings()

  if (settings.isPending) return null
  if (!settings.data) {
    return <ErrorMessage error={settings.error} onRetry={() => settings.refetch()} />
  }

  const { isEnabled } = settings.data

  return (
    <section
      aria-label="Assistente de IA"
      className={`flex flex-col gap-3 rounded-lg border p-3 ${isEnabled ? 'border-stone-200 bg-white' : 'border-amber-300 bg-amber-50'}`}
    >
      <div className="flex flex-wrap items-center justify-between gap-3">
        <p role="status" className="min-w-0 flex-1 basis-40">
          <span className="font-medium">{isEnabled ? 'IA ligada.' : 'IA desligada.'}</span>{' '}
          {!isEnabled && 'Quem escrever entra na lista de conversas transferidas.'}
        </p>
        {/* Travado, mas sem perder o foco: o mesmo botão serve para desfazer. */}
        <button
          type="button"
          aria-disabled={update.isPending}
          onClick={() => {
            if (!update.isPending) update.mutate({ isEnabled: !isEnabled })
          }}
          className={`${secondaryButton} aria-disabled:opacity-60`}
        >
          {isEnabled ? 'Desligar IA' : 'Ligar IA'}
        </button>
      </div>
      {update.error && <ErrorMessage error={update.error} />}
    </section>
  )
}
