/** Endereços das telas. `App` liga cada um à página dele. */
export const paths = {
  login: '/entrar',
  today: '/hoje',
  pilotReport: '/hoje/indicadores',
  contacts: '/clientes',
  newContact: '/clientes/novo',
  oldContacts: '/clientes/antigos',
  importContacts: '/clientes/importar',
  exportContacts: '/clientes/baixar',
  contact: (id: string) => `/clientes/${id}`,
  editContact: (id: string) => `/clientes/${id}/editar`,
  properties: '/imoveis',
  newProperty: '/imoveis/novo',
  property: (id: string) => `/imoveis/${id}`,
  faqs: '/perguntas',
  newFaq: '/perguntas/novo',
  faq: (id: string) => `/perguntas/${id}`,
}

/** Partes da ficha do cliente que um link pode abrir. */
export const conversationHash = '#conversa'
export const messageHash = (id: string) => `#mensagem-${id}`
