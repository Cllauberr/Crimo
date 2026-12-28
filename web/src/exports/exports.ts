import { useMutation } from '@tanstack/react-query'
import { useEffect, useRef } from 'react'
import { api, ApiError } from '../api/client'

const files = {
  contacts: { path: '/api/exports/contacts', name: 'clientes.csv' },
  history: { path: '/api/exports/history', name: 'historico.csv' },
} as const

export type ExportKind = keyof typeof files

/** Um navegador lento ainda pode estar lendo o arquivo logo depois do clique. */
export const releaseDelay = 60_000

/** Baixa um arquivo por vez. Sair da tela cancela o que não terminou. */
export function useDownload() {
  const current = useRef<AbortController>(null)
  // O arquivo não é devolvido, para não ficar guardado na memória do React Query.
  const { mutate, ...download } = useMutation({
    mutationFn: ({ kind, signal }: { kind: ExportKind; signal: AbortSignal }) =>
      downloadFile(kind, signal),
  })

  useEffect(() => () => current.current?.abort(), [])

  function start(kind: ExportKind) {
    // O segundo toque pode chegar antes de a tela mostrar que o download começou.
    if (current.current) return
    const controller = new AbortController()
    current.current = controller
    mutate({ kind, signal: controller.signal }, { onSettled: () => (current.current = null) })
  }

  return { ...download, kind: download.variables?.kind, start }
}

async function downloadFile(kind: ExportKind, signal: AbortSignal) {
  const { path, name } = files[kind]
  const { error, response } = await api.GET(path, { signal, parseAs: 'stream' })
  if (!response.ok) throw new ApiError(error, response.status)

  const content = await readToEnd(response)
  await confirmSession(signal)
  signal.throwIfAborted()
  save(content, name)
}

/** O corretor pode ter saído em outra aba durante o download, e o arquivo tem dados dos clientes. */
async function confirmSession(signal: AbortSignal) {
  const { error, response } = await api.GET('/api/auth/me', { signal })
  if (!response.ok) throw new ApiError(error, response.status)
}

/** A API corta a conexão quando falha no meio, e então a leitura dá erro em vez de terminar. */
async function readToEnd(response: Response) {
  try {
    return await response.blob()
  } catch {
    throw new ApiError(
      { title: 'O arquivo não chegou inteiro e não foi salvo. Tente de novo.' },
      response.status,
    )
  }
}

function save(content: Blob, name: string) {
  const link = document.createElement('a')
  link.href = URL.createObjectURL(content)
  link.download = name
  link.click()
  window.setTimeout(() => URL.revokeObjectURL(link.href), releaseDelay)
}
