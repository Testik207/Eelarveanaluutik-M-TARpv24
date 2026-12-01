export const sessionKey = 'eelarve-session'
export const expiredMessage = 'Seanss on aegunud. Logi uuesti sisse.'

export function readSession() {
  try {
    const raw = sessionStorage.getItem(sessionKey)
    if (!raw) return { session: null, notice: '' }
    const saved = JSON.parse(raw)
    if (typeof saved.accessToken !== 'string' || !saved.accessToken ||
        !Number.isFinite(Date.parse(saved.expiresAtUtc))) throw new Error('Invalid session')
    if (Date.parse(saved.expiresAtUtc) <= Date.now()) {
      sessionStorage.removeItem(sessionKey)
      return { session: null, notice: expiredMessage }
    }
    return { session: { accessToken: saved.accessToken, expiresAtUtc: saved.expiresAtUtc }, notice: '' }
  } catch {
    sessionStorage.removeItem(sessionKey)
    return { session: null, notice: '' }
  }
}

export function saveSession(session) {
  if (session) sessionStorage.setItem(sessionKey, JSON.stringify({
    accessToken: session.accessToken, expiresAtUtc: session.expiresAtUtc,
  }))
  else sessionStorage.removeItem(sessionKey)
}
