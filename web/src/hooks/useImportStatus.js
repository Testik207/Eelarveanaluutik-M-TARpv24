import { useCallback, useEffect, useState } from 'react'
import { useAuth } from '../auth/AuthContext.js'
import { createImportConnection } from '../live/importConnection.js'

export default function useImportStatus(id) {
  const { request, getAccessToken } = useAuth()
  const [version, setVersion] = useState(0)
  const [state, setState] = useState({ id: null, version: -1, data: null, status: 'loading', error: null })
  const reload = useCallback(() => setVersion(value => value + 1), [])
  useEffect(() => {
    if (!id) return
    const controller = new AbortController()
    const connection = createImportConnection(() => getAccessToken?.() || '')
    let poll, retry
    let latest = null
    let connected = false
    let finished = false
    let busy = false
    let refreshAgain = false
    const inactive = () => controller.signal.aborted || finished
    function scheduleRefresh() {
      clearTimeout(poll)
      if (!inactive()) poll = setTimeout(refresh, connected ? 30000 : 2000)
    }
    async function refresh() {
      if (inactive()) return
      if (busy) { refreshAgain = true; return }
      busy = true
      clearTimeout(poll)
      try {
        const data = await request(`/imports/${id}`, { signal: controller.signal })
        if (controller.signal.aborted) return
        latest = data
        setState({ id, version, data, status: 'ready', error: null })
        if (data.status === 'Completed' || data.status === 'Failed') {
          finished = true
          clearTimeout(retry)
          void connection.stop()
        }
      } catch (error) {
        if (controller.signal.aborted) return
        setState({ id, version, data: latest, status: 'error', error })
        if (error.status === 403 || error.status === 404) {
          finished = true
          clearTimeout(retry)
          void connection.stop()
        }
      } finally {
        busy = false
        if (!inactive()) {
          if (refreshAgain) { refreshAgain = false; void refresh() }
          else scheduleRefresh()
        }
      }
    }
    function changed(message) {
      if (message.importId === id && !inactive()) void refresh()
    }
    function reconnectLater() {
      clearTimeout(retry)
      if (!inactive()) retry = setTimeout(connect, 5000)
    }
    async function connect() {
      if (inactive()) return
      try {
        await connection.start()
        if (inactive()) { void connection.stop(); return }
        connected = true
        // Read after joining the group so updates missed during connection setup are recovered.
        void refresh()
      } catch {
        if (!inactive()) { connected = false; scheduleRefresh(); reconnectLater() }
      }
    }
    connection.on('ImportProgress', changed)
    connection.on('ImportCompleted', changed)
    connection.onreconnecting(() => { connected = false; scheduleRefresh() })
    connection.onreconnected(() => { if (!inactive()) { connected = true; void refresh() } })
    connection.onclose(() => { connected = false; if (!inactive()) { scheduleRefresh(); reconnectLater() } })
    void refresh()
    void connect()
    return () => {
      controller.abort()
      clearTimeout(poll)
      clearTimeout(retry)
      void connection.stop()
    }
  }, [id, version, request, getAccessToken])
  return { ...(state.id === id && state.version === version ? state : { data: null, status: 'loading', error: null }), reload }
}
