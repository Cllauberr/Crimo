import { Link } from 'react-router'
import { paths } from '../paths'
import { ErrorMessage } from '../ui/ErrorMessage'
import { formatCount } from './formatCount'
import { formatDuration } from './formatDuration'
import { usePilotReport, type PilotReport } from './pilotReport'

/** Indicadores do piloto (RF-021). Os textos dizem só o que cada número mede. */
export function PilotReportPage() {
  const report = usePilotReport()

  return (
    <main className="flex flex-col gap-6 p-4">
      <header>
        <Link
          to={paths.today}
          className="inline-flex min-h-11 items-center font-medium text-teal-700 underline"
        >
          Voltar para hoje
        </Link>
        <h1 className="text-2xl font-bold">Indicadores</h1>
        <p className="text-stone-600">
          Desde o começo do uso. Excluir um cliente pode diminuir os números.
        </p>
      </header>

      {report.isPending && <p role="status">Carregando…</p>}
      {report.error && (
        <ErrorMessage error={report.error} onRetry={() => report.refetch()}>
          {report.data && (
            <p className="mt-1 text-sm">Os números abaixo são da última vez que carregaram.</p>
          )}
        </ErrorMessage>
      )}
      {report.data && <Indicators report={report.data} />}
    </main>
  )
}

function Indicators({ report }: { report: PilotReport }) {
  const { medianFirstResponseSeconds: firstResponse } = report

  return (
    <dl className="divide-y divide-stone-200 rounded-lg border border-stone-200 bg-white">
      <Indicator
        name="Clientes que voltaram a conversar"
        value={contacts(report.reactivatedContacts)}
      >
        Quem escreveu depois de receber a mensagem de “Retomar clientes antigos”. Quem só pediu para
        parar não conta.
      </Indicator>
      <Indicator
        name="Clientes que foram para a etapa Visita"
        value={contacts(report.visitsFromReactivation)}
      >
        Dos que voltaram a conversar, quantos foram para essa etapa depois disso. Conta clientes, e
        não cada visita feita.
      </Indicator>
      <Indicator
        name="Clientes que foram para a etapa Negociação"
        value={contacts(report.proposalsFromReactivation)}
      >
        Dos que voltaram a conversar, quantos foram para essa etapa depois disso. Ela inclui
        proposta, documentação, contrato e financiamento: o número não diz quantas propostas foram
        feitas.
      </Indicator>
      <Indicator
        name="Dias de uso"
        value={
          report.activeDays === 0 ? 'Nenhum dia' : formatCount(report.activeDays, 'dia', 'dias')
        }
      >
        Dias em que você escreveu a um cliente ou mudou algo no sistema. Só entrar e olhar não
        conta.
      </Indicator>
      <Indicator
        name="Tempo até a primeira resposta"
        value={firstResponse === null ? 'Ainda sem dados' : formatDuration(firstResponse)}
      >
        Dos clientes que escreveram primeiro e já tiveram resposta, metade esperou até esse tempo. A
        resposta pode ser da IA ou sua. Quem ainda espera não entra na conta.
      </Indicator>
    </dl>
  )
}

function contacts(count: number) {
  return count === 0 ? 'Nenhum cliente' : formatCount(count, 'cliente', 'clientes')
}

type IndicatorProps = { name: string; value: string; children: string }

function Indicator({ name, value, children }: IndicatorProps) {
  return (
    <div className="flex flex-col gap-1 px-4 py-3">
      <dt className="font-medium">{name}</dt>
      <dd className="text-2xl font-bold">{value}</dd>
      <dd className="text-sm text-stone-600">{children}</dd>
    </div>
  )
}
