// Gera os tipos só das rotas que a tela já usa. Ao usar uma rota nova, acrescente-a aqui.
import { readFile, writeFile } from 'node:fs/promises'
import openapiTS, { astToString } from 'openapi-typescript'
import { parse } from 'yaml'

const usedPaths = [
  '/api/auth/login',
  '/api/auth/logout',
  '/api/auth/me',
  '/api/day',
  '/api/contacts',
  '/api/contacts/import',
  '/api/contacts/{contactId}',
  '/api/contacts/{contactId}/stage',
  '/api/contacts/{contactId}/consent',
  '/api/contacts/{contactId}/facts/{factId}',
  '/api/contacts/{contactId}/next-actions',
  '/api/contacts/{contactId}/messages',
  '/api/contacts/{contactId}/control',
  '/api/next-actions/{actionId}',
  '/api/properties',
  '/api/properties/{propertyId}',
  '/api/faqs',
  '/api/faqs/{faqId}',
  '/api/settings/ai',
  '/api/reactivation/candidates',
  '/api/reactivation/template',
  '/api/reactivation/batches',
  '/api/reactivation/batches/latest',
  '/api/exports/contacts',
  '/api/exports/history',
  '/api/reports/pilot',
]

const contract = parse(await readFile(process.argv[2], 'utf8'))
const paths = Object.fromEntries(
  usedPaths.map((path) => {
    if (!contract.paths[path]) throw new Error(`Rota fora do contrato: ${path}`)
    return [path, contract.paths[path]]
  }),
)

const components = {}
collectComponents(paths)

const types = await openapiTS({ openapi: contract.openapi, info: contract.info, paths, components })
await writeFile(new URL('../src/api/schema.d.ts', import.meta.url), astToString(types))

/** Copia só as partes do contrato que as rotas usadas citam, direta ou indiretamente. */
function collectComponents(node) {
  if (typeof node !== 'object' || node === null) return

  if (typeof node.$ref === 'string') {
    const [, , kind, name] = node.$ref.split('/')
    if (components[kind]?.[name]) return
    components[kind] = { ...components[kind], [name]: contract.components[kind][name] }
    collectComponents(contract.components[kind][name])
    return
  }

  Object.values(node).forEach(collectComponents)
}
