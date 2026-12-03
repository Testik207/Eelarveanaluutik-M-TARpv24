export class ApiError extends Error {
  constructor(status, problem) {
    super(problem?.title || 'Päring ebaõnnestus.')
    this.name = 'ApiError'
    this.status = status
    this.errors = problem?.errors || {}
  }
}

export async function apiRequest(path, { token, body, signal, method = 'GET' } = {}) {
  const isForm = body instanceof FormData
  const headers = { Accept: 'application/json' }
  if (token) headers.Authorization = `Bearer ${token}`
  if (body !== undefined && !isForm) headers['Content-Type'] = 'application/json'
  const response = await fetch(`/api${path}`, {
    method, headers, signal,
    body: body === undefined || isForm ? body : JSON.stringify(body),
  })
  const data = response.status === 204 ? null : await response.json().catch(() => null)
  if (!response.ok) throw new ApiError(response.status, data)
  if (response.status !== 204 && data === null) throw new Error('Vigane serveri vastus.')
  return data
}
