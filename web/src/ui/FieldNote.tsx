type FieldNoteProps = { id: string; hint?: string; error?: string }

export function FieldNote({ id, hint, error }: FieldNoteProps) {
  const note = error ?? hint
  if (!note) return null

  return (
    <p id={id} className={error ? 'text-sm text-red-700' : 'text-sm text-stone-600'}>
      {note}
    </p>
  )
}
