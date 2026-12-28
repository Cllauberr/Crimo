import { useLayoutEffect, useRef } from 'react'
import { ErrorMessage } from '../ui/ErrorMessage'
import { secondaryButton } from '../ui/styles'
import { useAiSettings, useUpdateAiSettings } from './aiSettings'

const states = {
  loading: { title: 'Vendo se a IA está ligada…', detail: '', button: 'Aguarde…' },
  on: { title: 'IA ligada.', detail: '', button: 'Desligar IA' },
  off: {
    title: 'IA desligada.',
    detail: 'Quem escrever entra na lista de conversas transferidas.',
    button: 'Ligar IA',
  },
  error: {
    title: 'Não deu para ver se a IA está ligada.',
    detail: '',
    button: 'Tentar de novo',
  },
}
const allStates = Object.values(states)

/** Desenhado pelo CSS, o texto reservado não aparece em busca na página nem em cópia. */
const reservedText = 'before:content-[attr(data-text)]'

/** Por quanto tempo o botão ignora os toques depois de mudar (Hipótese), em milissegundos. */
const settleTime = 800

const colors = {
  loading: 'border-stone-200 bg-white',
  on: 'border-stone-200 bg-white',
  off: 'border-amber-300 bg-amber-50',
  error: 'border-red-200 bg-red-50 text-red-800',
}

/**
 * Liga e desliga a IA inteira (RF-007).
 *
 * A seção tem o mesmo tamanho em todos os estados: se ela mudasse ao carregar, um toque no primeiro
 * cliente poderia cair em "Desligar IA". Para isso valer com qualquer letra, os textos de todos os
 * estados ficam invisíveis no mesmo lugar, e o mais comprido define o tamanho.
 */
export function AiSection() {
  const settings = useAiSettings()
  const update = useUpdateAiSettings()

  const isEnabled = settings.data?.isEnabled
  const state =
    isEnabled !== undefined ? (isEnabled ? 'on' : 'off') : settings.error ? 'error' : 'loading'
  const { title, detail, button } = states[state]

  // As ações dividem o mesmo lugar: o segundo toque em "Tentar de novo" cairia em "Desligar IA".
  const changedAt = useRef(0)
  useLayoutEffect(() => {
    changedAt.current = performance.now()
  }, [state])

  function handleClick() {
    if (performance.now() - changedAt.current < settleTime) return
    if (state === 'error') void settings.refetch()
    else if (!update.isPending) update.mutate({ isEnabled: !isEnabled })
  }

  return (
    <section
      aria-label="Assistente de IA"
      className={`flex flex-col gap-3 rounded-lg border p-3 ${colors[state]}`}
    >
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div className="grid min-w-0 flex-1 basis-40 items-center *:col-start-1 *:row-start-1">
          <p
            key={state === 'error' ? 'alert' : 'status'}
            role={state === 'error' ? 'alert' : 'status'}
          >
            <span className="font-medium">{title}</span> {detail}
          </p>
          {allStates.map((other) => (
            <p key={other.title} aria-hidden className="invisible">
              <span data-text={other.title} className={`${reservedText} font-medium`} />{' '}
              <span data-text={other.detail} className={reservedText} />
            </p>
          ))}
        </div>
        {/* Travado, mas sem perder o foco: o mesmo botão serve para desfazer. */}
        <button
          type="button"
          disabled={state === 'loading'}
          aria-disabled={update.isPending}
          onClick={handleClick}
          className={`${secondaryButton} aria-disabled:opacity-60`}
        >
          <span className="grid items-center *:col-start-1 *:row-start-1">
            <span>{button}</span>
            {allStates.map((other) => (
              <span
                key={other.button}
                aria-hidden
                data-text={other.button}
                className={`${reservedText} invisible`}
              />
            ))}
          </span>
        </button>
      </div>
      {update.error && <ErrorMessage error={update.error} />}
    </section>
  )
}
