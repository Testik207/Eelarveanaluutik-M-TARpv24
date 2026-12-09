import { act, fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { describe, expect, it, vi } from 'vitest'
import { AuthContext } from '../auth/AuthContext.js'
import Categories from './Categories.jsx'
import Dashboard from './Dashboard.jsx'
import Transactions from './Transactions.jsx'
import { today } from '../format.js'

vi.mock('../components/DashboardPanels.jsx', () => ({ default: () => null }))

const food = { id: 'food', name: 'Toit' }
const user = { displayName: 'Mari' }
const initialSummary = { income: 100, expenses: 20, balance: 80, budgetAmount: null, remainingBudget: null, isOverBudget: false }
function show(component, request) {
  return render(<MemoryRouter><AuthContext.Provider value={{ user, request }}>{component}</AuthContext.Provider></MemoryRouter>)
}
const problem = status => Object.assign(new Error('Request failed'), { status })

describe('categories', () => {
  it('creates, renames and deletes a category through the API', async () => {
    const browser = userEvent.setup()
    let records = []
    const request = vi.fn(async (path, options = {}) => {
      if (!options.method) return [...records]
      if (options.method === 'POST') records = [{ id: 'food', ...options.body }]
      if (options.method === 'PUT') records = [{ ...records[0], ...options.body }]
      if (options.method === 'DELETE') records = []
      return records[0] || null
    })
    show(<Categories />, request)
    expect(await screen.findByText(/Kategooriaid veel pole/)).toBeVisible()
    await browser.type(screen.getByLabelText('Nimi'), ' Toit ')
    await browser.click(screen.getByRole('button', { name: 'Salvesta kategooria' }))
    expect(await screen.findByRole('button', { name: 'Muuda Toit' })).toBeVisible()
    expect(request).toHaveBeenCalledWith('/categories', expect.objectContaining({ method: 'POST', body: { name: 'Toit' } }))
    await browser.click(screen.getByRole('button', { name: 'Muuda Toit' }))
    await browser.clear(screen.getByLabelText('Nimi'))
    await browser.type(screen.getByLabelText('Nimi'), 'Pood')
    await browser.click(screen.getByRole('button', { name: 'Salvesta kategooria' }))
    await browser.click(await screen.findByRole('button', { name: 'Kustuta Pood' }))
    expect(request.mock.calls.filter(([, options]) => options?.method === 'DELETE')).toHaveLength(0)
    await browser.click(within(screen.getByRole('alertdialog')).getByRole('button', { name: 'Kustuta' }))
    expect(await screen.findByText(/Kategooriaid veel pole/)).toBeVisible()
  })

  it('validates names and keeps an in-use category when the API returns 409', async () => {
    const browser = userEvent.setup()
    const request = vi.fn(async (_, options) => {
      if (options.method === 'DELETE') throw problem(409)
      return [food]
    })
    show(<Categories />, request)
    await screen.findByText('Toit')
    await browser.click(screen.getByRole('button', { name: 'Salvesta kategooria' }))
    expect(screen.getByRole('alert')).toHaveTextContent('Nimi peab olema 1-80 märki.')
    expect(request.mock.calls.filter(([, options]) => options?.method === 'POST')).toHaveLength(0)
    await browser.click(screen.getByRole('button', { name: 'Kustuta Toit' }))
    await browser.click(within(screen.getByRole('alertdialog')).getByRole('button', { name: 'Kustuta' }))
    expect(await screen.findByText(/Kirjet ei saa salvestada/)).toBeVisible()
    expect(screen.getByText('Toit')).toBeVisible()
  })
})

describe('monthly dashboard', () => {
  it('shows totals, validates a budget and saves a zero budget with an overspending warning', async () => {
    const browser = userEvent.setup()
    let summary = { ...initialSummary }
    const request = vi.fn(async (_, options = {}) => {
      if (options.method === 'PUT') summary = { ...summary, budgetAmount: options.body.amount, remainingBudget: options.body.amount - 20, isOverBudget: options.body.amount < 20 }
      return summary
    })
    show(<Dashboard />, request)
    expect(await screen.findByText('Määramata')).toBeVisible()
    await browser.type(screen.getByLabelText('Eelarve (EUR)'), '-1')
    await browser.click(screen.getByRole('button', { name: 'Salvesta eelarve' }))
    expect(screen.getByRole('alert')).toHaveTextContent('Sisesta summa')
    expect(request.mock.calls.filter(([, options]) => options?.method === 'PUT')).toHaveLength(0)
    await browser.clear(screen.getByLabelText('Eelarve (EUR)'))
    await browser.type(screen.getByLabelText('Eelarve (EUR)'), '0')
    await browser.click(screen.getByRole('button', { name: 'Salvesta eelarve' }))
    expect(await screen.findByRole('alert')).toHaveTextContent('eelarvet ületanud')
    expect(request).toHaveBeenCalledWith(`/budgets/${today().slice(0, 7)}`, expect.objectContaining({ method: 'PUT', body: { amount: 0 } }))
    expect(screen.getByText('Eelarve salvestatud.')).toBeVisible()
  })

  it('shows empty months and retries failed requests', async () => {
    const request = vi.fn().mockRejectedValueOnce(problem(500)).mockResolvedValue({ ...initialSummary, income: 0, expenses: 0, balance: 0 })
    show(<Dashboard />, request)
    expect(await screen.findByRole('alert')).toHaveTextContent('Serveriga ei saa ühendust.')
    fireEvent.click(screen.getByRole('button', { name: 'Proovi uuesti' }))
    expect(await screen.findByText(/Selles kuus pole veel tehinguid/)).toBeVisible()
  })

  it('ignores a stale month response when the user changes months', async () => {
    let resolveOld
    const oldRequest = new Promise(resolve => { resolveOld = resolve })
    const request = vi.fn().mockReturnValueOnce(oldRequest).mockResolvedValue({ ...initialSummary, income: 0, expenses: 0, balance: 0 })
    show(<Dashboard />, request)
    expect(screen.getByRole('status')).toHaveTextContent('Laadin andmeid')
    const previous = today().slice(0, 7) === '2026-11' ? '2026-10' : '2026-11'
    fireEvent.change(screen.getByLabelText('Kuu'), { target: { value: previous } })
    await screen.findByText(/Selles kuus pole veel tehinguid/)
    expect(request.mock.calls[0][1].signal.aborted).toBe(true)
    await act(async () => resolveOld({ ...initialSummary, isOverBudget: true, remainingBudget: -10, budgetAmount: 10 }))
    expect(screen.queryByText(/eelarvet ületanud/)).not.toBeInTheDocument()
    expect(screen.getByText(/Selles kuus pole veel tehinguid/)).toBeVisible()
  })
})

describe('transactions', () => {
  const transaction = { id: 'one', categoryId: 'food', categoryName: 'Toit', amount: 12.5, type: 'Expense', date: '2026-12-01', description: 'Groceries' }
  it('adds, edits and deletes transactions and rejects invalid amounts', async () => {
    const browser = userEvent.setup()
    let records = []
    const request = vi.fn(async (path, options = {}) => {
      if (path === '/categories') return [food]
      if (options.method === 'POST') records = [{ ...transaction, ...options.body }]
      if (options.method === 'PUT') records = [{ ...records[0], ...options.body }]
      if (options.method === 'DELETE') records = []
      return { items: [...records], totalCount: records.length, page: 1, totalPages: records.length ? 1 : 0 }
    })
    show(<Transactions />, request)
    await screen.findByRole('button', { name: 'Salvesta tehing' })
    await browser.click(screen.getByRole('button', { name: 'Salvesta tehing' }))
    expect(screen.getByRole('alert')).toHaveTextContent('Summa peab olema suurem kui 0')
    await browser.type(screen.getByLabelText('Summa (EUR)'), '12,50')
    await browser.selectOptions(screen.getByLabelText('Kategooria', { exact: true }), 'food')
    await browser.type(screen.getByLabelText('Kirjeldus', { exact: true }), 'Groceries')
    await browser.click(screen.getByRole('button', { name: 'Salvesta tehing' }))
    await browser.click(await screen.findByRole('button', { name: 'Muuda Groceries' }))
    expect(screen.getByLabelText('Summa (EUR)')).toHaveValue('12.5')
    await browser.selectOptions(screen.getByLabelText('Liik'), 'Income')
    await browser.click(screen.getByRole('button', { name: 'Salvesta tehing' }))
    expect(await screen.findByRole('cell', { name: 'Tulu' })).toBeVisible()
    expect(request).toHaveBeenCalledWith('/transactions/one', expect.objectContaining({ method: 'PUT', body: expect.objectContaining({ amount: 12.5, type: 'Income' }) }))
    await browser.click(screen.getByRole('button', { name: 'Kustuta Groceries' }))
    await browser.click(within(screen.getByRole('alertdialog')).getByRole('button', { name: 'Kustuta' }))
    expect(await screen.findByText(/Tehinguid ei leitud/)).toBeVisible()
  })

  it('sends filters, sort and pagination to the API and resets page when filters change', async () => {
    const browser = userEvent.setup()
    const request = vi.fn(async path => {
      if (path === '/categories') return [food]
      const params = new URLSearchParams(path.split('?')[1])
      return { items: [transaction], totalCount: 21, totalPages: 3, page: Number(params.get('page')) }
    })
    show(<Transactions />, request)
    await screen.findByRole('button', { name: 'Järgmine' })
    await browser.click(screen.getByRole('button', { name: 'Järgmine' }))
    await screen.findByText('21 kirjet · Leht 2 / 3')
    await browser.type(screen.getByLabelText('Otsi kirjeldusest'), 'Rimi')
    await browser.selectOptions(screen.getByLabelText('Kategooria filter'), 'food')
    await browser.selectOptions(screen.getByLabelText('Sordi'), 'amount')
    await browser.selectOptions(screen.getByLabelText('Järjestus'), 'asc')
    fireEvent.change(screen.getByLabelText('Alates'), { target: { value: '2026-12-01' } })
    fireEvent.change(screen.getByLabelText('Kuni'), { target: { value: '2026-12-31' } })
    await browser.click(screen.getByRole('button', { name: 'Rakenda filtrid' }))
    await screen.findByText('21 kirjet · Leht 1 / 3')
    const path = request.mock.calls.filter(([url]) => url.startsWith('/transactions?')).at(-1)[0]
    const params = new URLSearchParams(path.split('?')[1])
    expect(Object.fromEntries(params)).toMatchObject({ page: '1', from: '2026-12-01', to: '2026-12-31', category: 'food', search: 'Rimi', sortBy: 'amount', sortDirection: 'asc' })
    await browser.click(screen.getByRole('button', { name: 'Tühjenda filtrid' }))
    await waitFor(() => expect(request.mock.calls.at(-1)[0]).not.toContain('search=Rimi'))
  })

  it('rejects reversed date ranges and explains missing categories', async () => {
    const browser = userEvent.setup()
    const request = vi.fn(async path => path === '/categories' ? [] : { items: [], totalCount: 0, totalPages: 0, page: 1 })
    show(<Transactions />, request)
    expect(await screen.findByText(/Lisa kõigepealt/)).toBeVisible()
    expect(screen.getByRole('button', { name: 'Salvesta tehing' })).toBeDisabled()
    fireEvent.change(screen.getByLabelText('Alates'), { target: { value: '2026-12-31' } })
    fireEvent.change(screen.getByLabelText('Kuni'), { target: { value: '2026-12-01' } })
    const calls = request.mock.calls.length
    await browser.click(screen.getByRole('button', { name: 'Rakenda filtrid' }))
    expect(screen.getByRole('alert')).toHaveTextContent('Algus ei tohi olla lõpust hilisem.')
    expect(request).toHaveBeenCalledTimes(calls)
  })

  it('returns to the previous page after deleting the last row', async () => {
    const browser = userEvent.setup()
    let deleted = false
    const request = vi.fn(async (path, options = {}) => {
      if (path === '/categories') return [food]
      if (options.method === 'DELETE') { deleted = true; return null }
      const page = Number(new URLSearchParams(path.split('?')[1]).get('page'))
      return { items: [transaction], page, totalCount: deleted ? 10 : 11, totalPages: deleted ? 1 : 2 }
    })
    show(<Transactions />, request)
    await browser.click(await screen.findByRole('button', { name: 'Järgmine' }))
    await screen.findByText('11 kirjet · Leht 2 / 2')
    await browser.click(screen.getByRole('button', { name: 'Kustuta Groceries' }))
    await browser.click(within(screen.getByRole('alertdialog')).getByRole('button', { name: 'Kustuta' }))
    expect(await screen.findByText('10 kirjet · Leht 1 / 1')).toBeVisible()
  })
})
