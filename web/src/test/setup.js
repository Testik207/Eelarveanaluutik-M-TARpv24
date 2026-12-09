import '@testing-library/jest-dom/vitest'
import { cleanup } from '@testing-library/react'
import { afterEach, beforeEach, vi } from 'vitest'

beforeEach(() => { window.scrollTo = vi.fn() })

afterEach(() => {
  cleanup()
  sessionStorage.clear()
  localStorage.clear()
  document.documentElement.lang = 'et'
  vi.useRealTimers()
  vi.unstubAllGlobals()
})
