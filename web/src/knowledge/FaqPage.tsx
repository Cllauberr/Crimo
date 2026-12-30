import { useNavigate, useParams } from 'react-router'
import { describeError } from '../api/client'
import { paths } from '../paths'
import { Checkbox } from '../ui/Checkbox'
import { ErrorMessage } from '../ui/ErrorMessage'
import { Field } from '../ui/Field'
import { textOf } from '../ui/forms'
import { TextArea } from '../ui/TextArea'
import { useFaqForEdit, useSaveFaq, type Faq } from './knowledge'
import { KnowledgeForm } from './KnowledgeForm'

/** Cadastro e edição de pergunta frequente (RF-015). Sem `faqId`, cria uma nova. */
export function FaqPage() {
  const { faqId } = useParams()
  const faq = useFaqForEdit(faqId)

  return (
    <main key={faqId} className="flex flex-col gap-6 p-4">
      <h1 className="text-2xl font-bold">{faqId ? 'Editar pergunta' : 'Nova pergunta'}</h1>
      {faqId && faq.isPending && <p role="status">Carregando…</p>}
      {faq.error && <ErrorMessage error={faq.error} onRetry={() => faq.refetch()} />}
      {(!faqId || faq.data) && <FaqForm faq={faq.data} />}
    </main>
  )
}

function FaqForm({ faq }: { faq?: Faq }) {
  const navigate = useNavigate()
  const save = useSaveFaq(faq?.id)
  const fields = save.error ? describeError(save.error).fields : {}

  function handleSubmit(element: HTMLFormElement) {
    const form = new FormData(element)
    save.mutate(
      {
        question: textOf(form, 'question'),
        answer: textOf(form, 'answer'),
        isActive: form.has('isActive'),
      },
      { onSuccess: () => navigate(paths.faqs, { replace: Boolean(faq) }) },
    )
  }

  return (
    <KnowledgeForm
      cancelTo={paths.faqs}
      error={save.error}
      isSaving={save.isPending}
      onSubmit={handleSubmit}
    >
      <Field
        label="Pergunta"
        name="question"
        autoComplete="off"
        required
        maxLength={300}
        defaultValue={faq?.question}
        error={fields.question?.[0]}
      />
      <TextArea
        label="Resposta"
        name="answer"
        required
        maxLength={2000}
        defaultValue={faq?.answer}
        error={fields.answer?.[0]}
      />
      <Checkbox
        label="Ativa"
        name="isActive"
        hint="A IA só usa resposta ativa."
        defaultChecked={faq?.isActive ?? true}
      />
    </KnowledgeForm>
  )
}
