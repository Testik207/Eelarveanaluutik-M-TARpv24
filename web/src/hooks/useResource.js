import { useCallback, useEffect, useState } from 'react'
import { useAuth } from '../auth/AuthContext.js'

export default function useResource(path) {
  const { request } = useAuth()
  const [version, setVersion] = useState(0)
  const [state, setState] = useState({ path: null, version: -1, data: null, status: 'loading', error: null })
  const reload = useCallback(() => setVersion(value => value + 1), [])
  useEffect(() => {
    if (!path) return
    const controller = new AbortController()
    request(path, { signal: controller.signal }).then(data => {
      if (!controller.signal.aborted) setState({ path, version, data, status: 'ready', error: null })
    }).catch(error => {
      if (!controller.signal.aborted) setState({ path, version, data: null, status: 'error', error })
    })
    return () => controller.abort()
  }, [path, version, request])
  return { ...(state.path === path && state.version === version ? state : { data: null, status: 'loading', error: null }), reload }
}
