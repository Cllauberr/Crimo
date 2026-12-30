import { Link } from 'react-router'
import { paths } from '../paths'
import { ErrorMessage } from '../ui/ErrorMessage'
import { secondaryButton } from '../ui/styles'
import { useDownload, type ExportKind } from './exports'

type FileSectionProps = {
  kind: ExportKind
  title: string
  description: string
  button: string
  download: ReturnType<typeof useDownload>
}

/** Clientes e histórico em arquivos para planilha (RF-025 e UC-008). */
export function ExportPage() {
  const download = useDownload()

  return (
    <main className="flex flex-col gap-6 p-4">
      <header>
        <Link
          to={paths.contacts}
          className="inline-flex min-h-11 items-center font-medium text-teal-700 underline"
        >
          Voltar para clientes
        </Link>
        <h1 className="text-2xl font-bold">Baixar dados</h1>
        <p className="text-stone-600">Arquivos que abrem no Excel ou em outra planilha.</p>
      </header>

      <p className="rounded-lg bg-amber-50 p-3 text-amber-900">
        Os arquivos têm dados pessoais dos seus clientes: guarde com cuidado e não compartilhe.
      </p>

      <FileSection
        kind="contacts"
        title="Clientes"
        description="Uma linha por cliente, com telefone, etapa e aceite de mensagens."
        button="Baixar clientes"
        download={download}
      />
      <FileSection
        kind="history"
        title="Histórico"
        description="As mensagens, tarefas e mudanças de cada cliente. Áudios e imagens não vão junto."
        button="Baixar histórico"
        download={download}
      />
    </main>
  )
}

function FileSection({ kind, title, description, button, download }: FileSectionProps) {
  const isCurrent = download.kind === kind

  return (
    <section aria-labelledby={`${kind}-title`} className="flex flex-col gap-3">
      <h2 id={`${kind}-title`} className="text-lg font-bold">
        {title}
      </h2>
      <p>{description}</p>
      {/* Travado, mas sem perder o foco: o mesmo botão serve para tentar de novo. */}
      <button
        type="button"
        aria-disabled={download.isPending}
        onClick={() => download.start(kind)}
        className={`${secondaryButton} aria-disabled:opacity-60`}
      >
        {button}
      </button>
      {/* Sempre na página: o leitor de tela só anuncia o que muda dentro de um aviso que já existe.
          Vazio, a margem desconta o espaço que ele abriria. */}
      <p role="status" className="empty:-mt-3">
        {isCurrent && download.isPending && 'Baixando… Fique nesta tela até terminar.'}
        {isCurrent && download.isSuccess && 'Arquivo pronto. Procure nos downloads do aparelho.'}
      </p>
      {isCurrent && download.error && <ErrorMessage error={download.error} />}
    </section>
  )
}
