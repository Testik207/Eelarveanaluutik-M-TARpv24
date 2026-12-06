import { act, render, screen } from '@testing-library/react'
import { beforeEach, expect, it, vi } from 'vitest'
import { AuthContext } from '../auth/AuthContext.js'
import useImportStatus from './useImportStatus.js'
import { createImportConnection } from '../live/importConnection.js'

vi.mock('../live/importConnection.js', () => ({ createImportConnection: vi.fn() }))
let connection
let events
let reconnecting
let reconnected
let closed
const initial = { id: 'one', status: 'Pending', processedRows: 0 }
beforeEach(() => {
  vi.useFakeTimers()
  events = {}
  connection = {
    start: vi.fn().mockResolvedValue(), stop: vi.fn().mockResolvedValue(),
    on: (name, callback) => { events[name] = callback },
    onreconnecting: callback => { reconnecting = callback },
    onreconnected: callback => { reconnected = callback },
    onclose: callback => { closed = callback },
  }
  createImportConnection.mockReturnValue(connection)
})
function Probe() {
  const resource = useImportStatus('one')
  return <p>{resource.data ? `${resource.data.status}:${resource.data.processedRows}` : resource.status}</p>
}
function show(request) {
  return render(<AuthContext.Provider value={{ request, getAccessToken: () => 'current-token' }}><Probe /></AuthContext.Provider>)
}

it('uses the current access token and updates immediately on events for its own import', async () => {
  const request = vi.fn().mockResolvedValue(initial)
  show(request)
  await act(async () => {})
  expect(createImportConnection.mock.calls[0][0]()).toBe('current-token')
  const before = request.mock.calls.length
  await act(async () => vi.advanceTimersByTimeAsync(2000))
  expect(request).toHaveBeenCalledTimes(before)
  await act(async () => events.ImportProgress({ importId: 'other' }))
  expect(request).toHaveBeenCalledTimes(before)
  request.mockResolvedValue({ ...initial, status: 'Processing', processedRows: 100 })
  await act(async () => events.ImportProgress({ importId: 'one', processed: 100, total: 200 }))
  expect(screen.getByText('Processing:100')).toBeVisible()
  request.mockResolvedValue({ ...initial, status: 'Completed', processedRows: 200 })
  await act(async () => events.ImportCompleted({ importId: 'one' }))
  expect(screen.getByText('Completed:200')).toBeVisible()
  expect(connection.stop).toHaveBeenCalled()
})

it('refreshes missed progress after reconnecting and polls while disconnected', async () => {
  const request = vi.fn().mockResolvedValue(initial)
  show(request)
  await act(async () => {})
  const before = request.mock.calls.length
  await act(async () => reconnecting())
  request.mockResolvedValue({ ...initial, status: 'Processing', processedRows: 100 })
  await act(async () => vi.advanceTimersByTimeAsync(2000))
  expect(request.mock.calls.length).toBeGreaterThan(before)
  expect(screen.getByText('Processing:100')).toBeVisible()
  request.mockResolvedValue({ ...initial, status: 'Completed', processedRows: 200 })
  await act(async () => reconnected('connection-two'))
  expect(screen.getByText('Completed:200')).toBeVisible()
})

it('retries an initial connection failure and cleans up pending requests and timers', async () => {
  connection.start.mockRejectedValueOnce(new Error('Offline')).mockResolvedValue()
  const request = vi.fn().mockResolvedValue(initial)
  const view = show(request)
  await act(async () => {})
  await act(async () => vi.advanceTimersByTimeAsync(5000))
  expect(connection.start).toHaveBeenCalledTimes(2)
  const calls = request.mock.calls.length
  view.unmount()
  expect(request.mock.calls.at(-1)[1].signal.aborted).toBe(true)
  await act(async () => { closed(); events.ImportProgress({ importId: 'one' }); await vi.advanceTimersByTimeAsync(60000) })
  expect(request).toHaveBeenCalledTimes(calls)
})

it('coalesces overlapping events and reconciles state if a notification is missed', async () => {
  const request = vi.fn().mockResolvedValue(initial)
  show(request)
  await act(async () => {})
  let resolve
  request.mockReturnValueOnce(new Promise(done => { resolve = done }))
  const before = request.mock.calls.length
  await act(async () => { events.ImportProgress({ importId: 'one' }); events.ImportProgress({ importId: 'one' }) })
  expect(request).toHaveBeenCalledTimes(before + 1)
  request.mockResolvedValue({ ...initial, status: 'Processing', processedRows: 100 })
  await act(async () => resolve(initial))
  expect(request).toHaveBeenCalledTimes(before + 2)
  expect(screen.getByText('Processing:100')).toBeVisible()
  request.mockResolvedValue({ ...initial, status: 'Completed', processedRows: 200 })
  await act(async () => vi.advanceTimersByTimeAsync(30000))
  expect(screen.getByText('Completed:200')).toBeVisible()
})
