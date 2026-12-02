import { useEffect, useRef, useState } from 'react'
import { useAuth } from '../auth/AuthContext.js'

export default function useMutation() {
  const { request } = useAuth()
  const pending = useRef(null)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState(null)
  useEffect(() => () => pending.current?.abort(), [])
  async function run(path, options) {
    if (pending.current && !pending.current.signal.aborted) return { ok: false }
    const controller = new AbortController()
    pending.current = controller
    setBusy(true)
    setError(null)
    try {
      const data = await request(path, { ...options, signal: controller.signal })
      return { ok: !controller.signal.aborted, data }
    } catch (problem) {
      if (!controller.signal.aborted) setError(problem)
      return { ok: false }
    } finally {
      if (!controller.signal.aborted) setBusy(false)
      if (pending.current === controller) pending.current = null
    }
  }
  return { run, busy, error, clearError: () => setError(null) }
}
