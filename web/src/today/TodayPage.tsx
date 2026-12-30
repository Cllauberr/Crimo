import type { ReactNode } from 'react'
import { Link } from 'react-router'
import { useLogout } from '../auth/session'
import { noName } from '../contacts/contacts'
import { formatPhone } from '../contacts/formatPhone'
import { actionLabels } from '../contacts/nextActionTypes'
import { conversationHash, paths } from '../paths'
import { formatDateTime, formatDay, toInputs } from '../ui/dates'
import { ErrorMessage } from '../ui/ErrorMessage'
import { AiSection } from './AiSection'
import { useDay, type Day, type DayAction } from './day'

/** Lista do dia (RF-018): transferências no topo, depois o que atrasou e o que vence hoje. */
export function TodayPage() {
  const day = useDay()
  const logout = useLogout()

  return (
    <main className="flex flex-col gap-6 p-4">
      <header className="flex items-center justify-between gap-4">
        <div>
          <h1 className="text-2xl font-bold">Hoje</h1>
          {/* A linha da data já fica reservada, para nada descer quando ela chega. */}
          <p className="min-h-6 text-stone-600">{day.data && formatDay(day.data.date)}</p>
        </div>
        <button
          type="button"
          onClick={() => logout.mutate()}
          disabled={logout.isPending}
          className="min-h-11 px-2 font-medium text-teal-700 underline"
        >
          Sair
        </button>
      </header>
      {/* Antes de tudo o que chega depois: um toque não pode cair em outro lugar. */}
      <Link
        to={paths.pilotReport}
        className="flex min-h-11 items-center self-start font-medium text-teal-700 underline"
      >
        Ver indicadores
      </Link>
      {logout.error && <ErrorMessage error={logout.error} />}

      <AiSection />

      {day.isPending && <p role="status">Carregando…</p>}
      {day.error && <ErrorMessage error={day.error} onRetry={() => day.refetch()} />}
      {day.data && <DayLists day={day.data} />}
    </main>
  )
}

function DayLists({ day: { handoffs, actions } }: { day: Day }) {
  const overdue = actions.filter((item) => item.isOverdue)
  const dueToday = actions.filter((item) => !item.isOverdue)

  if (handoffs.length + actions.length === 0) {
    return (
      <p role="status" className="py-8 text-center text-stone-600">
        Nada atrasado e nada para hoje.
      </p>
    )
  }

  return (
    <>
      <DaySection title="Conversas transferidas" count={handoffs.length}>
        {handoffs.map(({ contact, handoff }) => (
          <DayItem
            key={handoff.id}
            contact={contact}
            title={handoff.summary}
            section={conversationHash}
          >
            Desde {formatDateTime(handoff.openedAt)}
          </DayItem>
        ))}
      </DaySection>
      <DaySection title="Atrasadas" count={overdue.length}>
        {overdue.map(({ contact, action }) => (
          <DayItem key={action.id} contact={contact} title={titleOf(action)}>
            <span className="text-red-700">{formatDateTime(action.dueAt)}</span>
          </DayItem>
        ))}
      </DaySection>
      <DaySection title="Para hoje" count={dueToday.length}>
        {dueToday.map(({ contact, action }) => (
          <DayItem key={action.id} contact={contact} title={titleOf(action)}>
            {toInputs(action.dueAt).time}
          </DayItem>
        ))}
      </DaySection>
    </>
  )
}

function titleOf({ type, note }: DayAction['action']) {
  return note ? `${actionLabels[type]}: ${note}` : actionLabels[type]
}

type DaySectionProps = { title: string; count: number; children: ReactNode }

function DaySection({ title, count, children }: DaySectionProps) {
  if (count === 0) return null

  return (
    <section className="flex flex-col gap-3">
      <h2 className="text-lg font-bold">
        {title} ({count})
      </h2>
      <ul className="divide-y divide-stone-200 rounded-lg border border-stone-200 bg-white">
        {children}
      </ul>
    </section>
  )
}

type DayItemProps = {
  contact: DayAction['contact']
  title: string
  /** Parte da ficha que abre primeiro. */
  section?: string
  children: ReactNode
}

function DayItem({ contact, title, section = '', children }: DayItemProps) {
  return (
    <li>
      <Link
        to={`${paths.contact(contact.id)}${section}`}
        className="flex min-h-16 flex-col px-4 py-3"
      >
        <span className="font-medium wrap-anywhere">
          {contact.name ?? (contact.phone ? formatPhone(contact.phone) : noName)}
        </span>
        <span className="wrap-anywhere">{title}</span>
        <span className="text-sm text-stone-600">{children}</span>
      </Link>
    </li>
  )
}
