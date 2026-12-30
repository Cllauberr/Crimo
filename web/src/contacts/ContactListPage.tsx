import { useEffect, useRef, useState } from 'react'
import { Link, useLocation, useNavigate, useSearchParams } from 'react-router'
import { paths } from '../paths'
import { ErrorMessage } from '../ui/ErrorMessage'
import { input, primaryButton, secondaryButton } from '../ui/styles'
import { useContactList } from './contacts'
import { formatPhone } from './formatPhone'
import { stageLabels, stages } from './stages'

const typingPause = 300

export function ContactListPage() {
  const [params, setParams] = useSearchParams()
  const state = useLocation().state as { erased?: boolean } | null
  const justErased = Boolean(state?.erased)
  // A busca e o filtro trocam o endereço e perdem o estado dele; o aviso continua até sair da tela.
  const [showsErased] = useState(justErased)
  const erasedNotice = useRef<HTMLParagraphElement>(null)
  const navigate = useNavigate()
  const search = params.get('busca') ?? ''
  const stage = stages.find((name) => name === params.get('etapa'))
  const [text, setText] = useState(search)
  const [appliedSearch, setAppliedSearch] = useState(search)
  const [sentSearch, setSentSearch] = useState<string>()
  const list = useContactList({ search: search || undefined, stage })
  const contacts = list.data?.pages.flatMap((page) => page.items) ?? []

  if (search !== appliedSearch) {
    setAppliedSearch(search)
    // O endereço também muda pela barra do app e pelo voltar do navegador, e o campo acompanha.
    // Só não acompanha a busca enviada daqui, para não apagar o que foi digitado nesse meio-tempo.
    if (search !== sentSearch) setText(search)
    setSentSearch(undefined)
  }

  useEffect(() => {
    if (!justErased) return
    // A ficha sumiu com o botão que tinha o foco.
    erasedNotice.current?.focus()
    // O navegador guarda o estado do endereço, e o aviso voltaria ao recarregar ou ao voltar.
    void navigate(paths.contacts, { replace: true })
  }, [justErased, navigate])

  // Busca só depois de uma pausa, para não fazer um pedido a cada letra.
  useEffect(() => {
    const value = text.trim()
    if (value === search) return
    const timer = window.setTimeout(() => {
      setSentSearch(value)
      setParams((current) => withFilter(current, 'busca', value), { replace: true })
    }, typingPause)
    return () => window.clearTimeout(timer)
  }, [text, search, setParams])

  return (
    <main className="flex flex-col gap-4 p-4">
      <header className="flex items-center justify-between gap-4">
        <h1 className="text-2xl font-bold">Clientes</h1>
        <Link to={paths.newContact} className={primaryButton}>
          Novo cliente
        </Link>
      </header>
      {showsErased && (
        <p
          ref={erasedNotice}
          role="status"
          tabIndex={-1}
          className="rounded-lg bg-teal-50 p-3 text-teal-900"
        >
          Os dados do cliente foram excluídos.
        </p>
      )}
      <div className="flex flex-wrap gap-x-6">
        <Link
          to={paths.oldContacts}
          className="flex min-h-11 items-center font-medium text-teal-700 underline"
        >
          Retomar clientes antigos
        </Link>
        <Link
          to={paths.importContacts}
          className="flex min-h-11 items-center font-medium text-teal-700 underline"
        >
          Importar clientes
        </Link>
        <Link
          to={paths.exportContacts}
          className="flex min-h-11 items-center font-medium text-teal-700 underline"
        >
          Baixar dados
        </Link>
      </div>

      <div className="flex flex-col gap-3 sm:flex-row">
        <input
          type="search"
          aria-label="Buscar por nome ou telefone"
          placeholder="Nome ou telefone"
          maxLength={200}
          value={text}
          onChange={(event) => setText(event.target.value)}
          className={input}
        />
        <select
          aria-label="Etapa"
          value={stage ?? ''}
          onChange={(event) =>
            setParams((current) => withFilter(current, 'etapa', event.target.value), {
              replace: true,
            })
          }
          className={input}
        >
          <option value="">Todas as etapas</option>
          {stages.map((name) => (
            <option key={name} value={name}>
              {stageLabels[name]}
            </option>
          ))}
        </select>
      </div>

      {list.isPending && <p role="status">Carregando…</p>}
      {list.error && <ErrorMessage error={list.error} onRetry={() => list.refetch()} />}
      {list.isSuccess && contacts.length === 0 && (
        <p role="status" className="py-8 text-center text-stone-600">
          {search || stage
            ? 'Nenhum cliente encontrado com esse filtro.'
            : 'Você ainda não cadastrou clientes.'}
        </p>
      )}

      {contacts.length > 0 && (
        <ul
          aria-busy={list.isPlaceholderData}
          className="divide-y divide-stone-200 rounded-lg border border-stone-200 bg-white"
        >
          {contacts.map((contact) => (
            <li key={contact.id}>
              <Link
                to={paths.contact(contact.id)}
                className="flex min-h-16 items-center justify-between gap-3 px-4 py-3"
              >
                <span className="min-w-0">
                  <span className="block font-medium wrap-anywhere">
                    {contact.name ?? 'Sem nome'}
                  </span>
                  <span className="block text-sm text-stone-600">{formatPhone(contact.phone)}</span>
                </span>
                <span className="shrink-0 text-sm text-stone-700">
                  {stageLabels[contact.stage]}
                </span>
              </Link>
            </li>
          ))}
        </ul>
      )}

      {list.hasNextPage && (
        <button
          type="button"
          onClick={() => list.fetchNextPage()}
          disabled={list.isFetchingNextPage}
          className={secondaryButton}
        >
          {list.isFetchingNextPage ? 'Carregando…' : 'Mostrar mais'}
        </button>
      )}
    </main>
  )
}

function withFilter(params: URLSearchParams, name: string, value: string) {
  if (value) params.set(name, value)
  else params.delete(name)
  return params
}
