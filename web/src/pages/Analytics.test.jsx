import { fireEvent, render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, it, vi } from 'vitest'
import { AuthContext } from '../auth/AuthContext.js'
import Analytics from './Analytics.jsx'
import { today } from '../format.js'

vi.mock('recharts', async importOriginal => {
  const original = await importOriginal()
  const { cloneElement } = await import('react')
  return { ...original, ResponsiveContainer: ({ children }) => cloneElement(children, { width: 500, height: 280 }) }
})
vi.mock('../components/ExpenseForecast.jsx', () => ({ default: () => null }))
const data = {
  month: today().slice(0, 7), totalExpenses: 35.25,
  categories: [{ categoryId: 'food', categoryName: 'Toit', expenses: 30.25 }, { categoryId: 'travel', categoryName: 'Transport', expenses: 5 }],
  months: [{ month: '2024-12', expenses: 0 }, { month: '2025-01', expenses: 35.25 }],
}
function show(request) { return render(<AuthContext.Provider value={{ request }}><Analytics /></AuthContext.Provider>) }

it('renders both charts and exposes readable category and month data in tables', async () => {
  const browser = userEvent.setup()
  const request = vi.fn().mockResolvedValue(data)
  show(request)
  expect(await screen.findByRole('figure', { name: 'Kulud kategooriate kaupa' })).toBeVisible()
  expect(screen.getByRole('figure', { name: 'Kulude muutumine kuude kaupa' })).toBeVisible()
  await browser.click(screen.getByText('Vaata andmeid tabelina'))
  const table = screen.getByRole('table', { name: 'Kategooriate kulud' })
  expect(within(table).getByRole('cell', { name: 'Toit' })).toBeVisible()
  expect(within(table).getByText(/30,25/)).toBeVisible()
  expect(screen.getByRole('table', { name: 'Kulud kuude kaupa' })).toBeVisible()
})

it('shows empty states and changes the month without showing old results', async () => {
  const request = vi.fn(async path => ({ ...data, month: path.slice(-7), categories: [], totalExpenses: 0, months: [{ month: path.slice(-7), expenses: 0 }] }))
  show(request)
  expect(await screen.findByText('Valitud kuus pole kulusid.')).toBeVisible()
  expect(screen.getByText('Selles ajavahemikus pole kulusid.')).toBeVisible()
  expect(screen.queryByRole('figure')).not.toBeInTheDocument()
  fireEvent.change(screen.getByLabelText('Analüüsi kuu'), { target: { value: '2024-02' } })
  await screen.findByText('veebruar 2024 · Kokku', { exact: false })
  expect(request).toHaveBeenLastCalledWith('/analytics/spending?month=2024-02', expect.anything())
})

it('offers a retry when analytics cannot be loaded', async () => {
  const request = vi.fn().mockRejectedValue(Object.assign(new Error('Offline'), { status: 500 }))
  show(request)
  expect(await screen.findByRole('alert')).toHaveTextContent('Serveriga ei saa ühendust.')
  expect(screen.getByRole('button', { name: 'Proovi uuesti' })).toBeEnabled()
})
