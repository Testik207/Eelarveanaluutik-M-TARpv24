import { useCallback, useEffect, useRef, useState } from 'react'
import { ApiError, apiRequest } from '../api.js'
import { AuthContext } from './AuthContext.js'
import { expiredMessage, readSession, saveSession } from './session.js'

export default function AuthProvider({ children }) {
  const [auth, setAuth] = useState(() => {
    const { session, notice } = readSession()
    return { session, user: null, status: session ? 'checking' : 'ready', notice }
  })
  const sessionRef = useRef(auth.session)
  const [retry, setRetry] = useState(0)

  const logout = useCallback((expectedToken, notice = '') => {
    if (expectedToken && sessionRef.current?.accessToken !== expectedToken) return
    sessionRef.current = null
    saveSession(null)
    setAuth({ session: null, user: null, status: 'ready', notice })
  }, [])

  const getAccessToken = useCallback(() => {
    const session = sessionRef.current
    if (!session || Date.parse(session.expiresAtUtc) <= Date.now()) {
      logout(session?.accessToken, expiredMessage)
      throw new ApiError(401)
    }
    return session.accessToken
  }, [logout])

  const request = useCallback(async (path, options = {}) => {
    const session = sessionRef.current
    if (!session || Date.parse(session.expiresAtUtc) <= Date.now()) {
      logout(session?.accessToken, expiredMessage)
      throw new ApiError(401)
    }
    try {
      return await apiRequest(path, { ...options, token: session.accessToken })
    } catch (error) {
      if (error.status === 401) logout(session.accessToken, expiredMessage)
      throw error
    }
  }, [logout])

  useEffect(() => {
    const session = auth.session
    if (!session || auth.user) return
    const controller = new AbortController()
    request('/auth/me', { signal: controller.signal }).then(user => {
      if (!controller.signal.aborted && sessionRef.current?.accessToken === session.accessToken)
        setAuth(current => ({ ...current, user, status: 'ready' }))
    }).catch(error => {
      if (!controller.signal.aborted && error.status !== 401 &&
          sessionRef.current?.accessToken === session.accessToken)
        setAuth(current => ({ ...current, status: 'error' }))
    })
    return () => controller.abort()
  }, [auth.session, auth.user, retry, request])

  useEffect(() => {
    if (!auth.session) return
    const session = auth.session
    const timeout = setTimeout(() => logout(session.accessToken, expiredMessage),
      Math.max(0, Date.parse(session.expiresAtUtc) - Date.now()))
    return () => clearTimeout(timeout)
  }, [auth.session, logout])

  async function authenticate(path, values, signal) {
    const data = await apiRequest(path, { method: 'POST', body: values, signal })
    if (signal?.aborted) return
    if (!data.accessToken || !data.user || !Number.isFinite(Date.parse(data.expiresAtUtc)) ||
        Date.parse(data.expiresAtUtc) <= Date.now()) throw new Error('Vigane serveri vastus.')
    const session = { accessToken: data.accessToken, expiresAtUtc: data.expiresAtUtc }
    saveSession(session)
    sessionRef.current = session
    setAuth({ session, user: data.user, status: 'ready', notice: '' })
  }

  function retrySession() {
    setAuth(current => ({ ...current, status: 'checking' }))
    setRetry(value => value + 1)
  }

  return <AuthContext.Provider value={{
    user: auth.user, status: auth.status, notice: auth.notice,
    login: (values, signal) => authenticate('/auth/login', values, signal),
    register: (values, signal) => authenticate('/auth/register', values, signal),
    logout: () => logout(), retrySession, request, getAccessToken,
  }}>{children}</AuthContext.Provider>
}
