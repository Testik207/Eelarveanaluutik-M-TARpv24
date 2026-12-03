import { useCallback, useEffect, useState } from 'react'
import { useAuth } from '../auth/AuthContext.js'

export default function useImportStatus(id) {
  const { request } = useAuth()
  const [version, setVersion] = useState(0)
  const [state, setState] = useState({ id: null, version: -1, data: null, status: 'loading', error: null })
  const reload = useCallback(() => setVersion(value => value + 1), [])
  useEffect(() => {
    if (!id) return
    const controller = new AbortController()
    let timer
    let latest = null
    async function refresh() {
      try {
        const data = await request(`/imports/${id}`, { signal: controller.signal })
        if (controller.signal.aborted) return
        latest = data
        setState({ id, version, data, status: 'ready', error: null })
        if (data.status === 'Pending' || data.status === 'Processing') timer = setTimeout(refresh, 2000)
      } catch (error) {
        if (!controller.signal.aborted) setState({ id, version, data: latest, status: 'error', error })
      }
    }
    refresh()
    return () => { controller.abort(); clearTimeout(timer) }
  }, [id, version, request])
  return { ...(state.id === id && state.version === version ? state : { data: null, status: 'loading', error: null }), reload }
}
