import { paths } from '../paths'
import { useFaqs } from './knowledge'
import { KnowledgeList } from './KnowledgeList'

export function FaqListPage() {
  return (
    <KnowledgeList
      title="Perguntas"
      description="Respostas prontas para a IA dar às dúvidas mais comuns."
      createLabel="Nova pergunta"
      emptyText="Você ainda não cadastrou perguntas."
      createPath={paths.newFaq}
      itemPath={paths.faq}
      list={useFaqs()}
    >
      {(faq) => (
        <>
          <span className="font-medium wrap-anywhere">{faq.question}</span>
          <span className="line-clamp-2 text-sm text-stone-600 wrap-anywhere">{faq.answer}</span>
          {!faq.isActive && <strong className="text-sm">Inativa</strong>}
        </>
      )}
    </KnowledgeList>
  )
}
