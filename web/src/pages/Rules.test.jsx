import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { expect, it, vi } from 'vitest'
import { AuthContext } from '../auth/AuthContext.js'
import Rules from './Rules.jsx'

const food = { id: 'food', name: 'Toit' }
function show(request) {
  return render(<MemoryRouter><AuthContext.Provider value={{ request }}><Rules /></AuthContext.Provider></MemoryRouter>)
}

it('creates, previews, edits and deletes rules through the API', async () => {
  const browser = userEvent.setup()
  let records = []
  const request = vi.fn(async (path, options = {}) => {
    if (path === '/categories') return [food]
    if (path === '/category-rules/match') return { ruleId: 'rule', categoryId: 'food', categoryName: 'Toit' }
    if (options.method === 'POST' || options.method === 'PUT') records = [{ id: 'rule', categoryName: 'Toit', ...options.body }]
    if (options.method === 'DELETE') records = []
    return [...records]
  })
  show(request)
  await screen.findByText(/Reegleid veel pole/)
  await browser.type(screen.getByLabelText('Märksõna'), ' Rimi ')
  await browser.selectOptions(screen.getByLabelText('Kategooria', { exact: true }), 'food')
  await browser.clear(screen.getByLabelText('Prioriteet'))
  await browser.type(screen.getByLabelText('Prioriteet'), '10')
  await browser.click(screen.getByRole('button', { name: 'Salvesta reegel' }))
  await screen.findByText('Rimi → Toit')
  expect(request).toHaveBeenCalledWith('/category-rules', expect.objectContaining({ method: 'POST', body: { keyword: 'Rimi', categoryId: 'food', priority: 10 } }))
  await browser.type(screen.getByLabelText('Tehingu kirjeldus'), 'RIMI Tallinn')
  await browser.click(screen.getByRole('button', { name: 'Leia kategooria' }))
  expect(await screen.findByText('Leitud kategooria: Toit')).toBeVisible()
  expect(request).toHaveBeenCalledWith('/category-rules/match', expect.objectContaining({ method: 'POST', body: { description: 'RIMI Tallinn' } }))
  await browser.click(screen.getByRole('button', { name: 'Muuda Rimi' }))
  await browser.clear(screen.getByLabelText('Märksõna'))
  await browser.type(screen.getByLabelText('Märksõna'), 'Rimi Tallinn')
  await browser.click(screen.getByRole('button', { name: 'Salvesta reegel' }))
  await screen.findByText('Rimi Tallinn → Toit')
  expect(screen.queryByText('Leitud kategooria: Toit')).not.toBeInTheDocument()
  expect(request).toHaveBeenCalledWith('/category-rules/rule', expect.objectContaining({ method: 'PUT' }))
  await browser.click(screen.getByRole('button', { name: 'Kustuta Rimi Tallinn' }))
  await browser.click(within(screen.getByRole('alertdialog')).getByRole('button', { name: 'Kustuta' }))
  expect(await screen.findByText(/Reegleid veel pole/)).toBeVisible()
})

it('validates rule fields and priority without sending invalid requests', async () => {
  const browser = userEvent.setup()
  const request = vi.fn(async path => path === '/categories' ? [food] : [])
  show(request)
  await screen.findByText(/Reegleid veel pole/)
  await browser.click(screen.getByRole('button', { name: 'Salvesta reegel' }))
  expect(screen.getByRole('alert')).toHaveTextContent('Märksõna peab olema 1-120 märki.')
  await browser.type(screen.getByLabelText('Märksõna'), 'Rimi')
  await browser.click(screen.getByRole('button', { name: 'Salvesta reegel' }))
  expect(screen.getByRole('alert')).toHaveTextContent('Vali kategooria.')
  await browser.selectOptions(screen.getByLabelText('Kategooria', { exact: true }), 'food')
  await browser.clear(screen.getByLabelText('Prioriteet'))
  await browser.type(screen.getByLabelText('Prioriteet'), '-1')
  await browser.click(screen.getByRole('button', { name: 'Salvesta reegel' }))
  expect(screen.getByRole('alert')).toHaveTextContent('Prioriteet peab olema täisarv 0-1000.')
  expect(request.mock.calls.filter(([, options]) => options?.method)).toHaveLength(0)
})

it('explains unmatched descriptions and hides the result after editing the description', async () => {
  const browser = userEvent.setup()
  const request = vi.fn(async (path, options) => {
    if (path === '/categories') return [food]
    if (options.method) return null
    return []
  })
  show(request)
  await screen.findByText(/Reegleid veel pole/)
  await browser.type(screen.getByLabelText('Tehingu kirjeldus'), 'Other shop')
  await browser.click(screen.getByRole('button', { name: 'Leia kategooria' }))
  expect(await screen.findByText('Sobivat reeglit ei leitud.')).toBeVisible()
  await browser.type(screen.getByLabelText('Tehingu kirjeldus'), ' 2')
  expect(screen.queryByText('Sobivat reeglit ei leitud.')).not.toBeInTheDocument()
})

it('keeps entered rule values after a server error', async () => {
  const browser = userEvent.setup()
  const request = vi.fn(async (path, options) => {
    if (path === '/categories') return [food]
    if (options.method) throw Object.assign(new Error('Failure'), { status: 500 })
    return []
  })
  show(request)
  await screen.findByText(/Reegleid veel pole/)
  await browser.type(screen.getByLabelText('Märksõna'), 'Rimi')
  await browser.selectOptions(screen.getByLabelText('Kategooria', { exact: true }), 'food')
  await browser.click(screen.getByRole('button', { name: 'Salvesta reegel' }))
  expect(await screen.findByRole('alert')).toHaveTextContent('Serveriga ei saa ühendust.')
  expect(screen.getByLabelText('Märksõna')).toHaveValue('Rimi')
})
