import { StrictMode } from 'react'
import { act, fireEvent, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import App from '../App.jsx'
import AuthProvider from './AuthProvider.jsx'
import { useAuth } from './AuthContext.js'
import { expiredMessage, sessionKey } from './session.js'

vi.mock('../components/DashboardPanels.jsx', () => ({ default: () => null }))

const profile = { id: 'user-id', displayName: 'Mari', email: 'mari@example.com', role: 'User' }
const response = (data, status = 200) => ({ ok: status < 400, status, json: async () => data })
const session = (lifetime = 60_000) => ({ accessToken: 'test-token', expiresAtUtc: new Date(Date.now() + lifetime).toISOString() })
let fetchMock

beforeEach(() => {
  fetchMock = vi.fn()
  vi.stubGlobal('fetch', fetchMock)
})

function show(path = '/account') {
  return render(<StrictMode><MemoryRouter initialEntries={[path]}><App /></MemoryRouter></StrictMode>)
}

async function fillLogin(user) {
  await user.type(screen.getByLabelText('E-post'), profile.email)
  await user.type(screen.getByLabelText('Parool', { exact: true }), 'correct-password')
}

describe('account forms', () => {
  it('protects the account page and logs in and out without storing the password', async () => {
    const user = userEvent.setup()
    const token = session()
    fetchMock.mockResolvedValue(response({ ...token, user: profile }))
    show()
    expect(screen.getByRole('heading', { name: 'Tere tulemast' })).toBeVisible()
    await fillLogin(user)
    await user.click(screen.getByRole('button', { name: 'Logi sisse' }))
    expect(await screen.findByRole('heading', { name: 'Tere, Mari!' })).toBeVisible()
    expect(fetchMock).toHaveBeenCalledTimes(1)
    const [url, options] = fetchMock.mock.calls[0]
    expect(url).toBe('/api/auth/login')
    expect(JSON.parse(options.body)).toEqual({ email: profile.email, password: 'correct-password' })
    expect(JSON.parse(sessionStorage.getItem(sessionKey))).toEqual(token)
    expect(sessionStorage.getItem(sessionKey)).not.toContain('password')
    await user.click(screen.getByRole('button', { name: 'Logi välja' }))
    expect(screen.getByRole('heading', { name: 'Tere tulemast' })).toBeVisible()
    expect(sessionStorage.getItem(sessionKey)).toBeNull()
  })

  it('registers with the fields expected by the API', async () => {
    const user = userEvent.setup()
    fetchMock.mockImplementation(async url => response(url === '/api/auth/register' ? { ...session(), user: profile } : { month: '2026-12', income: 0, expenses: 0, balance: 0, budgetAmount: null, remainingBudget: null, isOverBudget: false }, url === '/api/auth/register' ? 201 : 200))
    show('/register')
    await user.type(screen.getByLabelText('Nimi'), 'Mari')
    await fillLogin(user)
    await user.type(screen.getByLabelText('Parool uuesti'), 'correct-password')
    await user.click(screen.getByRole('button', { name: 'Loo konto' }))
    expect(await screen.findByRole('heading', { name: 'Ülevaade' })).toBeVisible()
    expect(fetchMock.mock.calls[0][0]).toBe('/api/auth/register')
    expect(JSON.parse(fetchMock.mock.calls[0][1].body)).toEqual({ email: profile.email, displayName: 'Mari', password: 'correct-password' })
  })

  it('validates required fields, email, password length and confirmation before requesting', async () => {
    const user = userEvent.setup()
    show('/register')
    await user.click(screen.getByRole('button', { name: 'Loo konto' }))
    expect(screen.getByLabelText('Nimi')).toHaveAttribute('aria-invalid', 'true')
    expect(screen.getByLabelText('E-post')).toHaveAttribute('aria-invalid', 'true')
    expect(screen.getByLabelText('Parool', { exact: true })).toHaveAttribute('aria-invalid', 'true')
    await user.type(screen.getByLabelText('Nimi'), 'Mari')
    await user.type(screen.getByLabelText('E-post'), 'wrong-email')
    await user.type(screen.getByLabelText('Parool', { exact: true }), 'short')
    await user.type(screen.getByLabelText('Parool uuesti'), 'different')
    await user.click(screen.getByRole('button', { name: 'Loo konto' }))
    expect(screen.getByText('Paroolid ei kattu.')).toBeVisible()
    expect(fetchMock).not.toHaveBeenCalled()
  })

  it.each([
    [401, 'Vale e-post või parool.'],
    [409, 'Selle e-postiga konto on juba olemas.'],
    [500, 'Serveriga ei saa ühendust. Proovi uuesti.'],
  ])('shows a useful error for HTTP %s', async (status, message) => {
    const user = userEvent.setup()
    fetchMock.mockResolvedValue(response({ title: 'Error' }, status))
    show('/login')
    await fillLogin(user)
    await user.click(screen.getByRole('button', { name: 'Logi sisse' }))
    expect(await screen.findByRole('alert')).toHaveTextContent(message)
    expect(sessionStorage.getItem(sessionKey)).toBeNull()
    expect(screen.getByRole('button', { name: 'Logi sisse' })).toBeEnabled()
  })

  it('displays API field validation and allows correcting it', async () => {
    const user = userEvent.setup()
    fetchMock.mockResolvedValue(response({ errors: { Email: ['The Email field is not a valid e-mail address.'] } }, 400))
    show('/login')
    await fillLogin(user)
    await user.click(screen.getByRole('button', { name: 'Logi sisse' }))
    expect(await screen.findByText('Sisesta korrektne e-posti aadress.')).toBeVisible()
    expect(screen.getByLabelText('E-post')).toHaveAttribute('aria-invalid', 'true')
    await user.type(screen.getByLabelText('E-post'), 'x')
    expect(screen.queryByText('Sisesta korrektne e-posti aadress.')).not.toBeInTheDocument()
  })

  it('handles a network failure and prevents duplicate submits while waiting', async () => {
    const user = userEvent.setup()
    let reject
    fetchMock.mockReturnValue(new Promise((_, fail) => { reject = fail }))
    show('/login')
    await fillLogin(user)
    await user.click(screen.getByRole('button', { name: 'Logi sisse' }))
    expect(screen.getByRole('button', { name: 'Palun oota...' })).toBeDisabled()
    expect(fetchMock).toHaveBeenCalledTimes(1)
    await act(async () => reject(new TypeError('Network failed')))
    expect(screen.getByRole('alert')).toHaveTextContent('Serveriga ei saa ühendust.')
  })

  it('ignores a pending login after navigating to registration', async () => {
    const user = userEvent.setup()
    let resolve
    fetchMock.mockReturnValue(new Promise(done => { resolve = done }))
    show('/login')
    await fillLogin(user)
    await user.click(screen.getByRole('button', { name: 'Logi sisse' }))
    const signal = fetchMock.mock.calls[0][1].signal
    await user.click(screen.getByRole('link', { name: 'Loo konto' }))
    expect(signal.aborted).toBe(true)
    await act(async () => resolve(response({ ...session(), user: profile })))
    expect(screen.getByRole('heading', { name: 'Loo konto' })).toBeVisible()
    expect(sessionStorage.getItem(sessionKey)).toBeNull()
  })
})

describe('sessions', () => {
  it('restores a session through the API using its bearer token', async () => {
    sessionStorage.setItem(sessionKey, JSON.stringify(session()))
    fetchMock.mockResolvedValue(response(profile))
    show('/account')
    expect(await screen.findByRole('heading', { name: 'Tere, Mari!' })).toBeVisible()
    expect(fetchMock).toHaveBeenCalledWith('/api/auth/me', expect.objectContaining({
      headers: expect.objectContaining({ Authorization: 'Bearer test-token' }),
    }))
  })

  it('rejects an expired saved session before requesting the API', () => {
    sessionStorage.setItem(sessionKey, JSON.stringify(session(-1000)))
    show()
    expect(screen.getByRole('heading', { name: 'Tere tulemast' })).toBeVisible()
    expect(screen.getByRole('status')).toHaveTextContent(expiredMessage)
    expect(sessionStorage.getItem(sessionKey)).toBeNull()
    expect(fetchMock).not.toHaveBeenCalled()
  })

  it('clears malformed stored session data', () => {
    sessionStorage.setItem(sessionKey, 'invalid json')
    show()
    expect(screen.getByRole('heading', { name: 'Tere tulemast' })).toBeVisible()
    expect(sessionStorage.getItem(sessionKey)).toBeNull()
  })

  it('clears a session rejected by the server with 401', async () => {
    sessionStorage.setItem(sessionKey, JSON.stringify(session()))
    fetchMock.mockResolvedValue(response({}, 401))
    show()
    expect(await screen.findByRole('heading', { name: 'Tere tulemast' })).toBeVisible()
    expect(screen.getByRole('status')).toHaveTextContent(expiredMessage)
    expect(sessionStorage.getItem(sessionKey)).toBeNull()
  })

  it('keeps the session during a network failure and supports retrying', async () => {
    sessionStorage.setItem(sessionKey, JSON.stringify(session()))
    fetchMock.mockRejectedValue(new TypeError('Network failed'))
    show()
    expect(await screen.findByRole('heading', { name: 'Ühendus puudub' })).toBeVisible()
    expect(sessionStorage.getItem(sessionKey)).not.toBeNull()
    fetchMock.mockResolvedValue(response(profile))
    fireEvent.click(screen.getByRole('button', { name: 'Proovi uuesti' }))
    expect(await screen.findByRole('heading', { name: 'Tere, Mari!' })).toBeVisible()
  })

  it('expires an active session without requiring another request', async () => {
    vi.useFakeTimers()
    sessionStorage.setItem(sessionKey, JSON.stringify(session(1000)))
    fetchMock.mockResolvedValue(response(profile))
    show()
    await act(async () => {})
    expect(screen.getByRole('heading', { name: 'Tere, Mari!' })).toBeVisible()
    await act(async () => vi.advanceTimersByTimeAsync(1001))
    expect(screen.getByRole('heading', { name: 'Tere tulemast' })).toBeVisible()
    expect(screen.getByRole('status')).toHaveTextContent(expiredMessage)
    expect(sessionStorage.getItem(sessionKey)).toBeNull()
  })

  it('does not restore a logged out profile when an old request finishes', async () => {
    sessionStorage.setItem(sessionKey, JSON.stringify(session()))
    let resolve
    fetchMock.mockReturnValue(new Promise(done => { resolve = done }))
    function Probe() {
      const { user, logout } = useAuth()
      return <><span>{user?.displayName || 'Guest'}</span><button onClick={logout}>Logout</button></>
    }
    render(<AuthProvider><Probe /></AuthProvider>)
    fireEvent.click(screen.getByRole('button', { name: 'Logout' }))
    await act(async () => resolve(response(profile)))
    expect(screen.getByText('Guest')).toBeVisible()
    expect(sessionStorage.getItem(sessionKey)).toBeNull()
  })

  it('signs out when a protected API request receives 401', async () => {
    sessionStorage.setItem(sessionKey, JSON.stringify(session()))
    fetchMock.mockResolvedValue(response(profile))
    function Probe() {
      const { user, request } = useAuth()
      return <><span>{user?.displayName || 'Guest'}</span>
        <button onClick={() => request('/transactions').catch(() => {})}>Load</button></>
    }
    render(<AuthProvider><Probe /></AuthProvider>)
    await screen.findByText('Mari')
    fetchMock.mockResolvedValue(response({}, 401))
    fireEvent.click(screen.getByRole('button', { name: 'Load' }))
    await waitFor(() => expect(screen.getByText('Guest')).toBeVisible())
    expect(sessionStorage.getItem(sessionKey)).toBeNull()
  })
})
