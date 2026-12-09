import { act, fireEvent, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter, Route, Routes, useNavigate } from 'react-router-dom'
import { expect, it, vi } from 'vitest'
import { AuthContext } from '../auth/AuthContext.js'
import { apiRequest } from '../api.js'
import Imports from './Imports.jsx'

vi.mock('../live/importConnection.js', () => ({
  createImportConnection: () => ({ start: async () => { throw new Error('Offline') }, stop: async () => {},
    on: () => {}, onclose: () => {}, onreconnecting: () => {}, onreconnected: () => {} }),
}))

const initial = { id: 'one', fileName: 'sample.csv', status: 'Pending', totalRows: 2, processedRows: 0, failedRows: 0, importedRows: 0, errors: [], hasMoreErrors: false }
function show(request, path = '/imports', extra = null) {
  return render(<MemoryRouter initialEntries={[path]}><AuthContext.Provider value={{ request }}>
    {extra}<Routes><Route path="/imports" element={<Imports />} /><Route path="/imports/:importId" element={<Imports />} /></Routes>
  </AuthContext.Provider></MemoryRouter>)
}

it('uploads multipart data and opens the returned import status URL', async () => {
  const browser = userEvent.setup()
  const request = vi.fn(async () => initial)
  show(request)
  const file = new File(['date,amount,type,description\n2026-12-03,1,Expense,Rimi'], 'sample.csv', { type: 'text/csv' })
  await browser.upload(screen.getByLabelText('CSV-fail'), file)
  await browser.click(screen.getByRole('button', { name: 'Impordi CSV' }))
  expect(await screen.findByText('Fail ootab töötlemise järjekorras.')).toBeVisible()
  expect(request.mock.calls[0][0]).toBe('/imports')
  expect(request.mock.calls[0][1].body).toBeInstanceOf(FormData)
  expect(request.mock.calls[0][1].body.get('file')).toBe(file)
  expect(request).toHaveBeenCalledWith('/imports/one', expect.objectContaining({ signal: expect.any(AbortSignal) }))
  expect(screen.getByRole('progressbar')).toHaveAttribute('max', '2')
  expect(screen.getByRole('link', { name: 'Laadi alla näidisfail' })).toHaveAttribute('href', '/sample-transactions.csv')
})

it('validates missing files, extensions, empty files and oversized files before requesting', async () => {
  const browser = userEvent.setup()
  const request = vi.fn()
  show(request)
  await browser.click(screen.getByRole('button', { name: 'Impordi CSV' }))
  expect(screen.getByRole('alert')).toHaveTextContent('Vali CSV-fail.')
  for (const file of [new File(['hello'], 'file.txt'), new File([], 'empty.csv'), new File([new Uint8Array(2 * 1024 * 1024 + 1)], 'big.csv')]) {
    fireEvent.change(screen.getByLabelText('CSV-fail'), { target: { files: [file] } })
    await browser.click(screen.getByRole('button', { name: 'Impordi CSV' }))
    expect(screen.getByRole('alert')).toBeVisible()
  }
  expect(request).not.toHaveBeenCalled()
})

it('shows validation errors and retains the selected file for correction or retry', async () => {
  const browser = userEvent.setup()
  const request = vi.fn().mockRejectedValue(Object.assign(new Error('Invalid'), { status: 400, errors: { File: ['The CSV structure is invalid. Check commas, quotes and column counts.'] } }))
  show(request)
  const file = new File(['wrong'], 'sample.csv')
  await browser.upload(screen.getByLabelText('CSV-fail'), file)
  await browser.click(screen.getByRole('button', { name: 'Impordi CSV' }))
  expect(await screen.findByRole('alert')).toHaveTextContent('CSV struktuur on vigane. Kontrolli komasid, jutumärke ja veergude arvu.')
  expect(screen.getByLabelText('CSV-fail').files[0]).toBe(file)
  expect(screen.getByRole('button', { name: 'Impordi CSV' })).toBeEnabled()
})

it('updates progress and row errors and stops polling after completion', async () => {
  vi.useFakeTimers()
  const request = vi.fn().mockResolvedValueOnce(initial)
    .mockResolvedValueOnce({ ...initial, status: 'Processing', processedRows: 1, importedRows: 1 })
    .mockResolvedValue({ ...initial, status: 'Completed', processedRows: 2, importedRows: 1, failedRows: 1, errors: [{ rowNumber: 3, message: 'Use a valid date in yyyy-MM-dd format.' }] })
  show(request, '/imports/one')
  await act(async () => {})
  expect(screen.getByText('Järjekorras')).toBeVisible()
  await act(async () => vi.advanceTimersByTimeAsync(2000))
  expect(screen.getByText('Töötlemisel')).toBeVisible()
  expect(screen.getByRole('progressbar')).toHaveAttribute('value', '1')
  await act(async () => vi.advanceTimersByTimeAsync(2000))
  expect(screen.getByText('Lõpetatud vigadega')).toBeVisible()
  expect(screen.getByText('Kasuta korrektset kuupäeva kujul yyyy-MM-dd.')).toBeVisible()
  expect(screen.getByRole('progressbar')).toHaveAttribute('value', '2')
  await act(async () => vi.advanceTimersByTimeAsync(6000))
  expect(request).toHaveBeenCalledTimes(3)
})

it('can reopen a status URL and retry a failed status request', async () => {
  const browser = userEvent.setup()
  const request = vi.fn().mockRejectedValueOnce(Object.assign(new Error('Network failed'), { status: 500 }))
    .mockResolvedValue({ ...initial, status: 'Completed', processedRows: 2, importedRows: 2 })
  show(request, '/imports/one')
  expect(await screen.findByRole('alert')).toHaveTextContent('Serveriga ei saa ühendust.')
  await browser.click(screen.getByRole('button', { name: 'Proovi uuesti' }))
  expect(await screen.findByText('Lõpetatud')).toBeVisible()
})

it('does not show private import details when the API returns 404', async () => {
  const request = vi.fn().mockRejectedValue(Object.assign(new Error('Not found'), { status: 404 }))
  show(request, '/imports/foreign')
  expect(await screen.findByRole('alert')).toHaveTextContent('Kirjet ei leitud.')
  expect(screen.queryByRole('progressbar')).not.toBeInTheDocument()
})

it('aborts old requests and ignores responses for a previous import', async () => {
  let resolve
  const request = vi.fn().mockReturnValueOnce(new Promise(done => { resolve = done }))
    .mockResolvedValue({ ...initial, id: 'two', fileName: 'new.csv', status: 'Completed', processedRows: 2, importedRows: 2 })
  function Switch() { const navigate = useNavigate(); return <button onClick={() => navigate('/imports/two')}>Switch</button> }
  const view = show(request, '/imports/one', <Switch />)
  fireEvent.click(screen.getByRole('button', { name: 'Switch' }))
  await screen.findByText('new.csv')
  expect(request.mock.calls[0][1].signal.aborted).toBe(true)
  await act(async () => resolve(initial))
  expect(screen.queryByText('sample.csv')).not.toBeInTheDocument()
  view.unmount()
  expect(request.mock.calls[1][1].signal.aborted).toBe(true)
})

it('lets the browser set the multipart boundary while preserving bearer authentication', async () => {
  const fetchMock = vi.fn().mockResolvedValue({ ok: true, status: 202, json: async () => initial })
  vi.stubGlobal('fetch', fetchMock)
  const body = new FormData()
  body.append('file', new File(['sample'], 'sample.csv'))
  await apiRequest('/imports', { method: 'POST', token: 'test-token', body })
  expect(fetchMock).toHaveBeenCalledWith('/api/imports', expect.objectContaining({ body, headers: { Accept: 'application/json', Authorization: 'Bearer test-token' } }))
})
