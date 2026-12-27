import { defineConfig } from '@playwright/test'
import { apiCommand, apiEnvironment, apiUrl, webCommand, webUrl } from './support/app'

// O Edge já vem no Windows e nas máquinas do GitHub, então não é preciso baixar um navegador.
const browser = {
  baseURL: webUrl,
  channel: 'msedge',
  locale: 'pt-BR',
  screenshot: 'only-on-failure',
} as const
const phone = { viewport: { width: 360, height: 800 }, isMobile: true, hasTouch: true } as const

export default defineConfig({
  // A fila da API atende uma conversa por vez: muitos testes juntos esperariam uns pelos outros.
  workers: 2,
  fullyParallel: true,
  forbidOnly: !!process.env.CI,
  // Sem novas tentativas: um teste que só às vezes passa precisa ser corrigido.
  retries: 0,
  // Criar o corretor abre um programa à parte, lento com a máquina ocupada.
  timeout: 60_000,
  reporter: process.env.CI ? [['github'], ['list']] : 'list',
  projects: [
    // Adianta o relógio da API inteira, então roda depois de todos os outros e um teste por vez.
    {
      name: 'tempo',
      testDir: 'time',
      use: { ...browser, ...phone },
      dependencies: ['api', 'celular', 'computador'],
      fullyParallel: false,
    },
    { name: 'api', testDir: 'api', use: { baseURL: apiUrl } },
    // A menor largura que a tela precisa atender (RNF-005).
    { name: 'celular', testDir: 'web', use: { ...browser, ...phone } },
    {
      name: 'computador',
      testDir: 'web',
      use: { ...browser, viewport: { width: 1280, height: 800 } },
    },
  ],
  webServer: [
    {
      name: 'API',
      command: apiCommand,
      env: apiEnvironment(),
      url: `${apiUrl}/health`,
      // Uma API já aberta pode estar no banco de desenvolvimento.
      reuseExistingServer: false,
    },
    { name: 'Tela', command: webCommand, url: webUrl, reuseExistingServer: false },
  ],
})
