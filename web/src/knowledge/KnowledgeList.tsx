import type { UseQueryResult } from '@tanstack/react-query'
import type { ReactNode } from 'react'
import { Link } from 'react-router'
import { ErrorMessage } from '../ui/ErrorMessage'
import { primaryButton } from '../ui/styles'

type KnowledgeListProps<Item> = {
  title: string
  description: string
  createLabel: string
  emptyText: string
  /** Endereço da lista; cada item abre em `path/id`. */
  path: string
  list: UseQueryResult<Item[]>
  children: (item: Item) => ReactNode
}

export function KnowledgeList<Item extends { id: string }>({
  title,
  description,
  createLabel,
  emptyText,
  path,
  list,
  children,
}: KnowledgeListProps<Item>) {
  return (
    <main className="flex flex-col gap-4 p-4">
      <header className="flex items-center justify-between gap-4">
        <h1 className="text-2xl font-bold">{title}</h1>
        <Link to={`${path}/novo`} className={primaryButton}>
          {createLabel}
        </Link>
      </header>
      <p className="text-stone-600">{description}</p>

      {list.isPending && <p role="status">Carregando…</p>}
      {list.error && <ErrorMessage error={list.error} onRetry={() => list.refetch()} />}
      {list.data?.length === 0 && (
        <p role="status" className="py-8 text-center text-stone-600">
          {emptyText}
        </p>
      )}
      {list.data && list.data.length > 0 && (
        <ul className="divide-y divide-stone-200 rounded-lg border border-stone-200 bg-white">
          {list.data.map((item) => (
            <li key={item.id}>
              <Link to={`${path}/${item.id}`} className="flex min-h-16 flex-col px-4 py-3">
                {children(item)}
              </Link>
            </li>
          ))}
        </ul>
      )}
    </main>
  )
}
