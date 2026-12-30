import { paths } from '../paths'
import { formatMoney } from '../ui/money'
import { useProperties } from './knowledge'
import { KnowledgeList } from './KnowledgeList'

export function PropertyListPage() {
  return (
    <KnowledgeList
      title="Imóveis"
      description="A IA só informa preço e disponibilidade do que está aqui."
      createLabel="Novo imóvel"
      emptyText="Você ainda não cadastrou imóveis."
      createPath={paths.newProperty}
      itemPath={paths.property}
      list={useProperties()}
    >
      {(property) => (
        <>
          <span className="font-medium wrap-anywhere">{property.name}</span>
          <span className="text-sm text-stone-600 wrap-anywhere">
            {property.type} · {property.neighborhood}
          </span>
          <span className="flex flex-wrap justify-between gap-x-3">
            {formatMoney(property.price)}
            {!property.isAvailable && <strong className="text-sm">Indisponível</strong>}
          </span>
        </>
      )}
    </KnowledgeList>
  )
}
