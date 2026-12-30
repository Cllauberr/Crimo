import { useState } from 'react'
import { useNavigate, useParams } from 'react-router'
import { describeError } from '../api/client'
import { paths } from '../paths'
import { Checkbox } from '../ui/Checkbox'
import { ErrorMessage } from '../ui/ErrorMessage'
import { Field } from '../ui/Field'
import { textOf } from '../ui/forms'
import { parseMoney, toMoneyInput } from '../ui/money'
import { TextArea } from '../ui/TextArea'
import { usePropertyForEdit, useSaveProperty, type Property } from './knowledge'
import { KnowledgeForm } from './KnowledgeForm'

/** Cadastro e edição de imóvel (RF-015). Sem `propertyId`, cria um novo. */
export function PropertyPage() {
  const { propertyId } = useParams()
  const property = usePropertyForEdit(propertyId)

  return (
    <main key={propertyId} className="flex flex-col gap-6 p-4">
      <h1 className="text-2xl font-bold">{propertyId ? 'Editar imóvel' : 'Novo imóvel'}</h1>
      {propertyId && property.isPending && <p role="status">Carregando…</p>}
      {property.error && <ErrorMessage error={property.error} onRetry={() => property.refetch()} />}
      {(!propertyId || property.data) && <PropertyForm property={property.data} />}
    </main>
  )
}

function PropertyForm({ property }: { property?: Property }) {
  const navigate = useNavigate()
  const save = useSaveProperty(property?.id)
  const [priceError, setPriceError] = useState<string>()
  const fields = save.error ? describeError(save.error).fields : {}

  function handleSubmit(element: HTMLFormElement) {
    const form = new FormData(element)
    const price = parseMoney(textOf(form, 'price'))

    if (price === undefined) {
      setPriceError('Escreva o valor como 150.000 ou 150.000,50.')
      element.querySelector<HTMLInputElement>('[name=price]')?.focus()
      return
    }

    setPriceError(undefined)
    save.mutate(
      {
        name: textOf(form, 'name'),
        type: textOf(form, 'type'),
        neighborhood: textOf(form, 'neighborhood'),
        price,
        isAvailable: form.has('isAvailable'),
        notes: textOf(form, 'notes'),
      },
      { onSuccess: () => navigate(paths.properties, { replace: Boolean(property) }) },
    )
  }

  return (
    <KnowledgeForm
      cancelTo={paths.properties}
      error={save.error}
      isSaving={save.isPending}
      onSubmit={handleSubmit}
    >
      <Field
        label="Nome"
        name="name"
        autoComplete="off"
        required
        maxLength={200}
        hint="Como você chama o imóvel na conversa com o cliente."
        defaultValue={property?.name}
        error={fields.name?.[0]}
      />
      <Field
        label="Tipo"
        name="type"
        autoComplete="off"
        required
        maxLength={100}
        hint="Como casa, apartamento ou terreno."
        defaultValue={property?.type}
        error={fields.type?.[0]}
      />
      <Field
        label="Bairro"
        name="neighborhood"
        autoComplete="off"
        required
        maxLength={100}
        defaultValue={property?.neighborhood}
        error={fields.neighborhood?.[0]}
      />
      <Field
        label="Valor em reais"
        name="price"
        inputMode="decimal"
        autoComplete="off"
        required
        hint="Como 150.000 ou 150.000,50."
        defaultValue={property && toMoneyInput(property.price)}
        error={priceError ?? fields.price?.[0]}
      />
      <Checkbox
        label="Disponível"
        name="isAvailable"
        hint="A IA não oferece imóvel indisponível."
        defaultChecked={property?.isAvailable ?? true}
      />
      <TextArea
        label="Observação"
        name="notes"
        maxLength={1000}
        hint="Quartos, área, o que fica perto. Pode ficar em branco."
        defaultValue={property?.notes ?? ''}
        error={fields.notes?.[0]}
      />
    </KnowledgeForm>
  )
}
