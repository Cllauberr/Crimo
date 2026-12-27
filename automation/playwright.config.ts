import { defineConfig } from '@playwright/test'
import { apiCommand, apiEnvironment, apiUrl } from './support/app'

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
  projects: [{ name: 'api', testDir: 'api', use: { baseURL: apiUrl } }],
  webServer: [
    {
      name: 'API',
      command: apiCommand,
      env: apiEnvironment(),
      url: `${apiUrl}/health`,
      // Uma API já aberta pode estar no banco de desenvolvimento.
      reuseExistingServer: false,
    },
  ],
})
