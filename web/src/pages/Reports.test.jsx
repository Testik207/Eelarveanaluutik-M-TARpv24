import { fireEvent, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, it, vi } from 'vitest'
import { AuthContext } from '../auth/AuthContext.js'
import Reports from './Reports.jsx'
import { previousMonth } from '../months.js'

const report = { id: 'report', month: '2024-02', income: 1000, expenses: 125.25, balance: 874.75, createdAtUtc: '2024-03-01T10:00:00Z' }
const missing = () => Object.assign(new Error('Missing'), { status: 404 })
function show(request) { return render(<AuthContext.Provider value={{ request }}><Reports /></AuthContext.Provider>) }

it('creates an absent report and displays saved totals after reloading', async () => {
  const browser = userEvent.setup()
  let saved = false
  const month = previousMonth(new Date().toISOString().slice(0, 7))
  const request = vi.fn(async (path, options = {}) => {
    if (options.method === 'POST') { saved = true; return { month, created: 1 } }
    if (!saved) throw missing()
    return { ...report, month }
  })
  show(request)
  await browser.click(await screen.findByRole('button', { name: 'Koosta aruanne' }))
  expect(await screen.findByText('Aruanne koostatud.')).toBeVisible()
  expect(await screen.findByText(/874,75/)).toBeVisible()
  expect(screen.getByText(/Hilisemad tehingumuudatused/)).toBeVisible()
  expect(request).toHaveBeenCalledWith('/reports/monthly', expect.objectContaining({ method: 'POST', body: { month } }))
  expect(screen.queryByRole('button', { name: 'Koosta aruanne' })).not.toBeInTheDocument()
})

it('changes months, supports empty reports and rejects an open month', async () => {
  const request = vi.fn().mockResolvedValue({ ...report, income: 0, expenses: 0, balance: 0 })
  show(request)
  await screen.findByText(/See on salvestatud aruanne/)
  fireEvent.change(screen.getByLabelText('Aruande kuu'), { target: { value: '2024-02' } })
  await screen.findByRole('heading', { name: 'veebruar 2024' })
  expect(request).toHaveBeenLastCalledWith('/reports/monthly/2024-02', expect.anything())
  const calls = request.mock.calls.length
  fireEvent.change(screen.getByLabelText('Aruande kuu'), { target: { value: new Date().toISOString().slice(0, 7) } })
  expect(screen.getByRole('alert')).toHaveTextContent('Vali lõpetatud kuu.')
  expect(request).toHaveBeenCalledTimes(calls)
})

it('shows server errors without pretending a report is missing', async () => {
  const request = vi.fn().mockRejectedValue(Object.assign(new Error('Offline'), { status: 500 }))
  show(request)
  expect(await screen.findByRole('alert')).toHaveTextContent('Serveriga ei saa ühendust.')
  expect(screen.queryByRole('button', { name: 'Koosta aruanne' })).not.toBeInTheDocument()
})
