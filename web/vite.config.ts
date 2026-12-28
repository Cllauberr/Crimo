import tailwindcss from '@tailwindcss/vite'
import react from '@vitejs/plugin-react'
import { VitePWA } from 'vite-plugin-pwa'
import { defineConfig } from 'vitest/config'

export default defineConfig({
  plugins: [
    react(),
    tailwindcss(),
    VitePWA({
      registerType: 'autoUpdate',
      // Sem isto, o app instalado abriria a tela no lugar das respostas da API.
      workbox: { navigateFallbackDenylist: [/^\/api/, /^\/health/] },
      manifest: {
        name: 'crimo',
        short_name: 'crimo',
        description: 'Acompanhamento de clientes para corretores de imóveis',
        lang: 'pt-BR',
        display: 'standalone',
        start_url: '/',
        theme_color: '#0f766e',
        background_color: '#fafaf9',
        icons: [
          { src: '/icon-192.png', sizes: '192x192', type: 'image/png' },
          { src: '/icon-512.png', sizes: '512x512', type: 'image/png' },
          { src: '/icon-512.png', sizes: '512x512', type: 'image/png', purpose: 'maskable' },
        ],
      },
    }),
  ],
  server: {
    port: 5173,
    strictPort: true,
    proxy: {
      '/api': {
        target: 'http://localhost:5080',
        // Quando a API corta a resposta no meio, o Vite deixaria a tela esperando para sempre.
        configure: (proxy) =>
          proxy.on('proxyRes', (answer, _request, response) =>
            answer.on('close', () => {
              if (!answer.complete) response.destroy()
            }),
          ),
      },
    },
  },
  test: {
    environment: 'jsdom',
    setupFiles: './src/test-setup.ts',
    // Maior que a espera por um elemento, para a falha dizer o que faltou na tela.
    testTimeout: 15_000,
  },
})
