import { useEffect, useRef, useState } from 'react'
import { useNavigate } from 'react-router'
import { paths } from '../paths'
import { ErrorMessage } from '../ui/ErrorMessage'
import { dangerButton, secondaryButton } from '../ui/styles'
import { useEraseContact } from './contacts'

/** Exclusão dos dados a pedido do cliente (RF-023 e UC-008). */
export function EraseSection({ contactId }: { contactId: string }) {
  const [isConfirming, setIsConfirming] = useState(false)
  const title = useRef<HTMLHeadingElement>(null)

  function close() {
    setIsConfirming(false)
    // A confirmação some, e o foco não pode sumir com ela.
    title.current?.focus()
  }

  return (
    <section aria-labelledby="erase-title" className="flex flex-col gap-3">
      <h2 id="erase-title" ref={title} tabIndex={-1} className="text-lg font-bold">
        Exclusão de dados
      </h2>
      {isConfirming ? (
        <Confirmation contactId={contactId} onClose={close} />
      ) : (
        <>
          <p>Use quando o cliente pedir para apagar os dados dele.</p>
          <button type="button" onClick={() => setIsConfirming(true)} className={secondaryButton}>
            Excluir dados do cliente
          </button>
        </>
      )}
    </section>
  )
}

function Confirmation({ contactId, onClose }: { contactId: string; onClose: () => void }) {
  const navigate = useNavigate()
  const erase = useEraseContact(contactId, () =>
    navigate(paths.contacts, { replace: true, state: { erased: true } }),
  )
  const heading = useRef<HTMLHeadingElement>(null)
  const isBusy = useRef(false)

  useEffect(() => heading.current?.focus(), [])

  function handleErase() {
    // O botão só trava no desenho seguinte; dois toques rápidos fariam o pedido duas vezes.
    if (isBusy.current) return
    isBusy.current = true
    // Só o erro libera: depois de excluir, a tela muda e não há o que pedir de novo.
    erase.mutate(undefined, { onError: () => (isBusy.current = false) })
  }

  function handleClose() {
    // Fechar esconderia uma exclusão em andamento, e pareceria que ela foi cancelada.
    if (!isBusy.current) onClose()
  }

  return (
    <div
      role="group"
      aria-labelledby="erase-confirmation-title"
      className="flex flex-col gap-3 rounded-lg border border-red-300 bg-white p-4"
    >
      <h3 id="erase-confirmation-title" ref={heading} tabIndex={-1} className="font-medium">
        Excluir os dados deste cliente?
      </h3>
      <p>
        O nome, o telefone, a conversa e as anotações são apagados do sistema. Não dá para desfazer.
      </p>
      <p className="text-sm text-stone-600">
        A conversa continua no WhatsApp do cliente. Se ele escrever de novo, começa um cadastro
        novo.
      </p>
      {erase.error && <ErrorMessage error={erase.error} takesFocus />}
      <button
        type="button"
        disabled={erase.isPending}
        onClick={handleErase}
        className={dangerButton}
      >
        {erase.isPending ? 'Excluindo…' : 'Excluir de vez'}
      </button>
      <button
        type="button"
        disabled={erase.isPending}
        onClick={handleClose}
        className={secondaryButton}
      >
        Voltar
      </button>
    </div>
  )
}
