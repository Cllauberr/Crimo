/** Mostra "+5588999990001" como "(88) 99999-0001". Número de outro país fica como está. */
export function formatPhone(phone: string | null) {
  // Quem escreve pelo WhatsApp com nome de usuário pode não mostrar o número.
  if (phone === null) return 'Sem telefone'
  return phone.replace(/^\+55(\d{2})(\d{4,5})(\d{4})$/, '($1) $2-$3')
}
