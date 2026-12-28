import { ErrorMessage } from '../ui/ErrorMessage'
import { secondaryButton } from '../ui/styles'
import { useAiSettings, useUpdateAiSettings } from './aiSettings'

/** Liga e desliga a IA inteira (RF-007). */
export function AiSection() {
  const settings = useAiSettings()
  const update = useUpdateAiSettings()

  if (settings.error && !settings.data) {
    return <ErrorMessage error={settings.error} onRetry={() => settings.refetch()} />
  }

  // Enquanto não se sabe, a seção já ocupa o lugar dela: se chegasse depois da lista, um toque no
  // primeiro cliente poderia cair em "Desligar IA".
  const isEnabled = settings.data?.isEnabled

  return (
    <section
      aria-label="Assistente de IA"
      className={`flex flex-col gap-3 rounded-lg border p-3 ${isEnabled === false ? 'border-amber-300 bg-amber-50' : 'border-stone-200 bg-white'}`}
    >
      <div className="flex flex-wrap items-center justify-between gap-3">
        {/* No celular, cabe o texto mais comprido, para a lista não descer com a IA desligada. */}
        <p role="status" className="min-h-24 min-w-0 flex-1 basis-40 content-center sm:min-h-12">
          <span className="font-medium">{statusOf(isEnabled)}</span>{' '}
          {isEnabled === false && 'Quem escrever entra na lista de conversas transferidas.'}
        </p>
        {/* Travado, mas sem perder o foco: o mesmo botão serve para desfazer. */}
        <button
          type="button"
          disabled={isEnabled === undefined}
          aria-disabled={update.isPending}
          onClick={() => {
            if (!update.isPending) update.mutate({ isEnabled: !isEnabled })
          }}
          className={`${secondaryButton} aria-disabled:opacity-60`}
        >
          {isEnabled === undefined ? 'Aguarde…' : isEnabled ? 'Desligar IA' : 'Ligar IA'}
        </button>
      </div>
      {update.error && <ErrorMessage error={update.error} />}
    </section>
  )
}

function statusOf(isEnabled: boolean | undefined) {
  if (isEnabled === undefined) return 'Vendo se a IA está ligada…'
  return isEnabled ? 'IA ligada.' : 'IA desligada.'
}
