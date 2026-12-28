import '@testing-library/jest-dom/vitest'
import { cleanup, configure } from '@testing-library/react'
import { afterEach, vi } from 'vitest'

// O padrão, de 1 segundo, não basta com o computador ocupado.
configure({ asyncUtilTimeout: 5000 })

// O jsdom não desenha a página e por isso não tem rolagem.
Element.prototype.scrollIntoView = () => {}

afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
  window.dispatchEvent(new Event('online'))
})
