import { render, screen, within } from '@testing-library/react'
import { expect, it, vi } from 'vitest'
import { AuthContext } from '../auth/AuthContext.js'
import ExpenseForecast from './ExpenseForecast.jsx'

function show(request) { return render(<AuthContext.Provider value={{ request }}><ExpenseForecast /></AuthContext.Provider>) }

it('explains the calculation and displays the forecast and the months behind it', async () => {
  const request = vi.fn().mockResolvedValue({ month: '2027-01', amount: 100.01, availableMonths: 3, requiredMonths: 3,
    basis: [{ month: '2026-09', expenses: 100 }, { month: '2026-10', expenses: 100 }, { month: '2026-11', expenses: 100.02 }] })
  show(request)
  expect(await screen.findByText('jaanuar 2027')).toBeVisible()
  expect(screen.getByText(/100,01/)).toBeVisible()
  expect(screen.getByText(/Käimasolevat kuud ei arvestata/)).toBeVisible()
  const table = screen.getByRole('table', { name: 'Prognoosi aluseks olevad kuud' })
  expect(within(table).getByRole('cell', { name: 'november 2026' })).toBeVisible()
  expect(within(table).getByText(/100,02/)).toBeVisible()
})

it('shows insufficient history without inventing a forecast amount', async () => {
  show(vi.fn().mockResolvedValue({ month: '2027-01', amount: null, requiredMonths: 3, availableMonths: 1, basis: [{ month: '2026-11', expenses: 20 }] }))
  expect(await screen.findByText(/Andmetega lõpetatud kuid: 1/)).toBeVisible()
  expect(screen.getByText(/vähemalt 3 lõpetatud kuu/)).toBeVisible()
  expect(document.querySelector('.forecast-amount')).not.toBeInTheDocument()
})

it('displays a zero forecast as a value and offers retry on failure', async () => {
  const request = vi.fn().mockRejectedValueOnce(Object.assign(new Error('Offline'), { status: 500 }))
    .mockResolvedValue({ month: '2027-01', amount: 0, availableMonths: 3, requiredMonths: 3, basis: [] })
  const { fireEvent } = await import('@testing-library/react')
  show(request)
  expect(await screen.findByRole('alert')).toHaveTextContent('Serveriga ei saa ühendust.')
  fireEvent.click(screen.getByRole('button', { name: 'Proovi uuesti' }))
  expect(await screen.findByText(/0,00/)).toBeVisible()
})
