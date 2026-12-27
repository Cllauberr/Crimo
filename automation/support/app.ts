import { execFileSync, spawn } from 'node:child_process'
import { fileURLToPath } from 'node:url'

/** O mesmo endereço que a tela usa para falar com a API. */
export const apiUrl = 'http://localhost:5080'
export const webUrl = 'http://localhost:5173'

const apiFolder = fileURLToPath(new URL('../../api/', import.meta.url))
const apiProject = fileURLToPath(new URL('../../api/src/Crimo.Api/', import.meta.url))
const apiProgram = `${apiProject}bin/Debug/net10.0/Crimo.Api.dll`

export const apiCommand = `dotnet "${apiProgram}"`

/** A versão que vai para publicação, já compilada, e não a de desenvolvimento. */
export const webCommand = 'npm --prefix ../web run preview -- --port 5173 --strictPort'

let environment: Record<string, string> | undefined

/** A API sobe sempre no banco de teste, com o WhatsApp e a IA simulados. */
export function apiEnvironment() {
  environment ??= {
    ConnectionStrings__Crimo: findTestDatabase(),
    ASPNETCORE_ENVIRONMENT: 'Development',
    ASPNETCORE_URLS: apiUrl,
    WhatsApp__AppSecret: 'segredo ficticio da automacao',
    // Todos os testes entram do mesmo endereço; o limite real tem teste próprio na API.
    Auth__LoginAttemptsPerMinute: '1000',
    // Abre a rota que adianta o relógio. Só existe em desenvolvimento.
    Simulation__AllowClockChange: 'true',
  }
  return environment
}

/** No GitHub vem do ambiente; no computador, do mesmo lugar que os testes da API usam. */
function findTestDatabase() {
  const connection =
    process.env.ConnectionStrings__CrimoTest ?? readSecret('ConnectionStrings:CrimoTest')

  if (!connection) {
    throw new Error('Configure ConnectionStrings:CrimoTest com dotnet user-secrets. Veja o README.')
  }

  if (!/(^|;)\s*Database=[^;]*_test\s*(;|$)/i.test(connection)) {
    throw new Error('Os testes só rodam em um banco com nome terminado em "_test".')
  }

  return connection
}

function readSecret(name: string) {
  const output = execFileSync(
    'dotnet',
    ['user-secrets', 'list', '--json', '--project', apiProject],
    { cwd: apiFolder, encoding: 'utf8' },
  )
  // O comando cerca o JSON com linhas de comentário.
  const secrets = JSON.parse(output.replace(/^\/\/.*$/gm, '')) as Record<string, string>
  return secrets[name]
}

/** Roda um comando de terminal da API e responde às perguntas dele. */
export function runApiCommand(command: string, answers: string[]) {
  return new Promise<void>((resolve, reject) => {
    const child = spawn('dotnet', [apiProgram, command], {
      cwd: apiProject,
      env: { ...process.env, ...apiEnvironment() },
    })
    let output = ''
    child.stdout.on('data', (data) => (output += data))
    child.stderr.on('data', (data) => (output += data))
    child.on('error', reject)
    child.on('close', (code) =>
      code === 0 ? resolve() : reject(new Error(`${command} terminou com ${code}:\n${output}`)),
    )
    child.stdin.end(answers.map((answer) => `${answer}\n`).join(''))
  })
}
