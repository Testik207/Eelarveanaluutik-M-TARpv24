import { fireEvent, render, screen, within } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { expect, it, vi } from 'vitest'
import { AuthContext } from '../auth/AuthContext.js'
import DashboardPanels from './DashboardPanels.jsx'

vi.mock('recharts', async importOriginal => {
  const original = await importOriginal()
  const { cloneElement } = await import('react')
  return { ...original, ResponsiveContainer: ({ children }) => cloneElement(children, { width: 500, height: 245 }) }
})

const analytics = { month: '2024-02', totalExpenses: 12.5, categories: [{ categoryId: 'food', categoryName: 'Toit', expenses: 12.5 }], months: [{ month: '2024-01', expenses: 20 }, { month: '2024-02', expenses: 12.5 }] }
const transaction = { id: 'one', date: '2024-02-29', description: 'Rimi Tallinn', categoryName: 'Toit', type: 'Expense', amount: 12.5 }
const forecast = { month: '2024-04', amount: 15.75, availableMonths: 3, requiredMonths: 3, basis: [] }
function show(request, month = '2024-02') {
  return render(<MemoryRouter><AuthContext.Provider value={{ request }}><DashboardPanels month={month} /></AuthContext.Provider></MemoryRouter>)
}
const response = path => path.startsWith('/transactions?') ? { items: [transaction] } : path === '/analytics/forecast' ? forecast : analytics

it('shows live chart, recent transactions and forecast data with a leap-month transaction range', async () => {
  const request = vi.fn(async path => response(path))
  show(request)
  const table = await screen.findByRole('table', { name: 'Viimased tehingud' })
  expect(within(table).getByRole('cell', { name: '29.02.2024' })).toBeVisible()
  expect(within(table).getByText('Rimi Tallinn')).toBeVisible()
  expect(within(table).getByText(/-12,50/)).toBeVisible()
  expect(screen.getByRole('figure', { name: 'Kulud kategooriate kaupa' })).toBeVisible()
  expect(screen.getByRole('figure', { name: 'Kulude muutumine kuude kaupa' })).toBeVisible()
  expect(screen.getByText(/15,75/)).toBeVisible()
  expect(screen.getByRole('link', { name: 'Vaata arvutust' })).toHaveAttribute('href', '/analytics')
  expect(request).toHaveBeenCalledWith('/transactions?from=2024-02-01&to=2024-02-29&sortBy=date&sortDirection=desc&page=1&pageSize=5', expect.anything())
})

it('leaves recent transactions and forecast usable if chart loading fails, then retries just the charts', async () => {
  let fail = true
  const request = vi.fn(async path => {
    if (path.startsWith('/analytics/spending') && fail) throw Object.assign(new Error('Offline'), { status: 500 })
    return response(path)
  })
  show(request)
  expect(await screen.findByRole('alert')).toHaveTextContent('Serveriga ei saa ühendust.')
  expect(screen.getByRole('table', { name: 'Viimased tehingud' })).toBeVisible()
  expect(screen.getByText(/15,75/)).toBeVisible()
  fail = false
  fireEvent.click(screen.getByRole('button', { name: 'Proovi uuesti' }))
  expect(await screen.findByRole('figure', { name: 'Kulud kategooriate kaupa' })).toBeVisible()
  expect(request.mock.calls.filter(([path]) => path.startsWith('/transactions?'))).toHaveLength(1)
})

it('handles an empty non-leap month and insufficient history without inventing sample numbers', async () => {
  const request = vi.fn(async path => path.startsWith('/transactions?') ? { items: [] } : path === '/analytics/forecast' ?
    { ...forecast, amount: null, availableMonths: 0 } : { ...analytics, categories: [], months: [], totalExpenses: 0 })
  show(request, '2023-02')
  expect(await screen.findByText('Valitud kuus pole kulusid.')).toBeVisible()
  expect(screen.getByText('Selles kuus pole veel tehinguid.')).toBeVisible()
  expect(screen.getByText(/Andmetega lõpetatud kuid: 0/)).toBeVisible()
  expect(document.querySelector('.forecast-amount')).toBeNull()
  expect(request).toHaveBeenCalledWith('/transactions?from=2023-02-01&to=2023-02-28&sortBy=date&sortDirection=desc&page=1&pageSize=5', expect.anything())
})
