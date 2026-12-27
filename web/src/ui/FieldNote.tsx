type FieldNoteProps = { id: string; hint?: string; error?: string }

export function FieldNote({ id, hint, error }: FieldNoteProps) {
  const note = error ?? hint
  if (!note) return null

  return (
    <p
      id={id}
      className={`text-sm whitespace-pre-line ${error ? 'text-red-700' : 'text-stone-600'}`}
    >
      {note}
    </p>
  )
}
