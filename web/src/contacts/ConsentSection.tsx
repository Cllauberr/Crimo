import { useEffect, useRef, useState, type FormEvent } from 'react'
import { describeError } from '../api/client'
import { ErrorMessage } from '../ui/ErrorMessage'
import { Field } from '../ui/Field'
import { primaryButton, secondaryButton } from '../ui/styles'
import { useRegisterConsent, type Contact } from './contacts'

type Answer = 'Granted' | 'Revoked'

const statusTexts: Record<Contact['consent'], string> = {
  Unknown: 'Sem resposta registrada. O sistema não inicia conversa com este cliente.',
  Granted: 'Aceitou receber mensagens.',
  Revoked: 'Pediu para não receber mensagens. As retomadas foram canceladas.',
}
const answerTexts: Record<Answer, { button: string; title: string; hint: string }> = {
  Granted: {
    button: 'Registrar aceite',
    title: 'O cliente aceitou receber mensagens',
    hint: 'Exemplo: falou por telefone',
  },
  Revoked: {
    button: 'Registrar recusa',
    title: 'O cliente não quer receber mensagens',
    hint: 'Exemplo: pediu pessoalmente. As retomadas marcadas serão canceladas.',
  },
}

/** Aceite e recusa de mensagens (RF-013). */
export function ConsentSection({ contact }: { contact: Contact }) {
  const [answer, setAnswer] = useState<Answer>()
  const title = useRef<HTMLHeadingElement>(null)

  function close() {
    setAnswer(undefined)
    // O formulário some, e o foco não pode sumir com ele.
    title.current?.focus()
  }

  return (
    <section aria-labelledby="consent-title" className="flex flex-col gap-3">
      <h2 id="consent-title" ref={title} tabIndex={-1} className="text-lg font-bold">
        Aceite de mensagens
      </h2>
      <p role="status">{statusTexts[contact.consent]}</p>
      {answer ? (
        <ConsentForm key={answer} contactId={contact.id} answer={answer} onClose={close} />
      ) : (
        <div className="flex flex-wrap gap-3">
          {(['Granted', 'Revoked'] as const)
            .filter((option) => option !== contact.consent)
            .map((option) => (
              <button
                key={option}
                type="button"
                onClick={() => setAnswer(option)}
                className={secondaryButton}
              >
                {answerTexts[option].button}
              </button>
            ))}
        </div>
      )}
    </section>
  )
}

type ConsentFormProps = { contactId: string; answer: Answer; onClose: () => void }

function ConsentForm({ contactId, answer, onClose }: ConsentFormProps) {
  const register = useRegisterConsent(contactId)
  const heading = useRef<HTMLHeadingElement>(null)
  const { title, hint } = answerTexts[answer]

  useEffect(() => heading.current?.focus(), [])

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const origin = String(new FormData(event.currentTarget).get('origin'))
    register.mutate({ status: answer, origin }, { onSuccess: onClose })
  }

  return (
    <form
      aria-label={title}
      onSubmit={handleSubmit}
      className="flex flex-col gap-4 rounded-lg border border-stone-300 bg-white p-4"
    >
      <h3 ref={heading} tabIndex={-1} className="font-medium">
        {title}
      </h3>
      <Field
        label="Como ele respondeu"
        name="origin"
        hint={hint}
        autoComplete="off"
        required
        maxLength={200}
        error={register.error ? describeError(register.error).fields.origin?.[0] : undefined}
      />
      {register.error && <ErrorMessage error={register.error} takesFocus />}
      <button type="submit" disabled={register.isPending} className={primaryButton}>
        {register.isPending ? 'Salvando…' : 'Salvar'}
      </button>
      <button
        type="button"
        onClick={onClose}
        disabled={register.isPending}
        className={secondaryButton}
      >
        Voltar
      </button>
    </form>
  )
}
