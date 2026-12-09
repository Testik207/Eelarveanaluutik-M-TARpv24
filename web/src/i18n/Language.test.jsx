import { fireEvent, render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { expect, it, vi } from 'vitest'
import App from '../App.jsx'
import { AuthContext } from '../auth/AuthContext.js'
import { sessionKey } from '../auth/session.js'
import LanguageProvider from './LanguageProvider.jsx'
import LanguageSwitcher from '../components/LanguageSwitcher.jsx'
import { ErrorMessage } from '../components/Feedback.jsx'
import Analytics from '../pages/Analytics.jsx'
import { createLocale, languageKey } from './locale.js'

vi.mock('recharts', async importOriginal => {
  const original = await importOriginal()
  const { cloneElement } = await import('react')
  return { ...original, ResponsiveContainer: ({ children }) => cloneElement(children, { width: 500, height: 245 }) }
})

function show(path = '/register') {
  return render(<MemoryRouter initialEntries={[path]}><App /></MemoryRouter>)
}
const response = data => ({ ok: true, status: 200, json: async () => data })

it('switches all three languages and preserves form values and validation messages', async () => {
  const user = userEvent.setup()
  const request = vi.fn()
  vi.stubGlobal('fetch', request)
  show()
  await user.type(screen.getByLabelText('Nimi'), 'Mari')
  await user.type(screen.getByLabelText('E-post'), 'mari@example.com')
  await user.type(screen.getByLabelText('Parool', { exact: true }), 'short')
  await user.click(screen.getByRole('button', { name: 'Loo konto' }))
  expect(screen.getByText('Parool peab olema 8-128 märki.')).toBeVisible()
  await user.selectOptions(screen.getByRole('combobox', { name: 'Keel' }), 'ru')
  expect(screen.getByRole('heading', { name: 'Создать аккаунт' })).toBeVisible()
  expect(screen.getByLabelText('Имя')).toHaveValue('Mari')
  expect(screen.getByLabelText('Эл. почта')).toHaveValue('mari@example.com')
  expect(screen.getByLabelText('Пароль', { exact: true })).toHaveValue('short')
  expect(screen.getByText('Пароль должен содержать от 8 до 128 символов.')).toBeVisible()
  expect(document.documentElement.lang).toBe('ru')
  await user.selectOptions(screen.getByRole('combobox', { name: 'Язык' }), 'en')
  expect(screen.getByRole('heading', { name: 'Create account' })).toBeVisible()
  expect(screen.getByText('Password must contain 8-128 characters.')).toBeVisible()
  await user.selectOptions(screen.getByRole('combobox', { name: 'Language' }), 'et')
  expect(screen.getByRole('heading', { name: 'Loo konto' })).toBeVisible()
  expect(screen.getByLabelText('E-post')).toHaveValue('mari@example.com')
  expect(request).not.toHaveBeenCalled()
})

it('restores the selected language after remounting', () => {
  const view = show('/login')
  fireEvent.change(screen.getByRole('combobox', { name: 'Keel' }), { target: { value: 'en' } })
  expect(localStorage.getItem(languageKey)).toBe('en')
  view.unmount()
  show('/login')
  expect(screen.getByRole('heading', { name: 'Welcome back' })).toBeVisible()
  expect(screen.getByRole('combobox', { name: 'Language' })).toHaveValue('en')
  expect(document.documentElement.lang).toBe('en')
})

it('uses Estonian for invalid saved languages and still switches if storage is blocked', () => {
  localStorage.setItem(languageKey, 'fr')
  const view = show('/login')
  expect(screen.getByRole('heading', { name: 'Tere tulemast' })).toBeVisible()
  view.unmount()
  const read = vi.spyOn(Storage.prototype, 'getItem').mockImplementation(() => { throw new Error('Blocked') })
  const write = vi.spyOn(Storage.prototype, 'setItem').mockImplementation(() => { throw new Error('Blocked') })
  try {
    show('/login')
    fireEvent.change(screen.getByRole('combobox', { name: 'Keel' }), { target: { value: 'ru' } })
    expect(screen.getByRole('heading', { name: 'Добро пожаловать' })).toBeVisible()
  } finally { read.mockRestore(); write.mockRestore() }
})

it('keeps the session and selected route while translating navigation and account details', async () => {
  const token = { accessToken: 'test-token', expiresAtUtc: new Date(Date.now() + 60_000).toISOString() }
  sessionStorage.setItem(sessionKey, JSON.stringify(token))
  const request = vi.fn().mockResolvedValue(response({ id: 'one', displayName: 'Mari', email: 'mari@example.com', role: 'User' }))
  vi.stubGlobal('fetch', request)
  show('/account')
  expect(await screen.findByRole('heading', { name: 'Tere, Mari!' })).toBeVisible()
  fireEvent.change(screen.getByRole('combobox', { name: 'Keel' }), { target: { value: 'ru' } })
  expect(screen.getByRole('heading', { name: 'Привет, Mari!' })).toBeVisible()
  expect(screen.getByRole('navigation', { name: 'Главное меню' })).toBeVisible()
  expect(screen.getByRole('link', { name: 'Операции' })).toHaveAttribute('href', '/transactions')
  expect(screen.getByText('Пользователь')).toBeVisible()
  fireEvent.change(screen.getByRole('combobox', { name: 'Язык' }), { target: { value: 'en' } })
  expect(screen.getByRole('heading', { name: 'Hello, Mari!' })).toBeVisible()
  expect(screen.getByRole('link', { name: 'Transactions' })).toHaveAttribute('href', '/transactions')
  expect(JSON.parse(sessionStorage.getItem(sessionKey))).toEqual(token)
  expect(request).toHaveBeenCalledTimes(1)
})

it('translates server validation messages without freezing them in the previous language', () => {
  render(<LanguageProvider><LanguageSwitcher /><ErrorMessage error={{ status: 400, errors: {
    File: ['The CSV file is empty.', 'Use a valid date in yyyy-MM-dd format.'],
  } }} /></LanguageProvider>)
  expect(screen.getByRole('alert')).toHaveTextContent('CSV-fail on tühi.')
  fireEvent.change(screen.getByRole('combobox', { name: 'Keel' }), { target: { value: 'ru' } })
  expect(screen.getByRole('alert')).toHaveTextContent('CSV-файл пустой.')
  expect(screen.getByRole('alert')).toHaveTextContent('Укажи корректную дату в формате yyyy-MM-dd.')
  fireEvent.change(screen.getByRole('combobox', { name: 'Язык' }), { target: { value: 'en' } })
  expect(screen.getByRole('alert')).toHaveTextContent('The CSV file is empty.')
})

it('translates charts, forecast months and amounts without reloading data or changing the selected month', async () => {
  const request = vi.fn(async path => path === '/analytics/forecast' ? {
    month: '2027-01', amount: 1250.5, availableMonths: 3, requiredMonths: 3,
    basis: [{ month: '2026-11', expenses: 1250.5 }],
  } : { month: '2026-11', totalExpenses: 1250.5,
    categories: [{ categoryId: 'one', categoryName: 'Minu toit', expenses: 1250.5 }],
    months: [{ month: '2026-11', expenses: 1250.5 }],
  })
  render(<MemoryRouter><LanguageProvider><AuthContext.Provider value={{ request }}>
    <LanguageSwitcher /><Analytics />
  </AuthContext.Provider></LanguageProvider></MemoryRouter>)
  await screen.findByRole('figure', { name: 'Kulud kategooriate kaupa' })
  fireEvent.change(screen.getByLabelText('Analüüsi kuu'), { target: { value: '2026-11' } })
  await screen.findByText('november 2026 · Kokku', { exact: false })
  const calls = request.mock.calls.length
  fireEvent.change(screen.getByRole('combobox', { name: 'Keel' }), { target: { value: 'ru' } })
  expect(screen.getByRole('figure', { name: 'Расходы по категориям' })).toBeVisible()
  expect(screen.getByText('январь 2027 г.')).toBeVisible()
  expect(screen.getByLabelText('Месяц анализа')).toHaveValue('2026-11')
  expect(screen.getByText('Minu toit', { selector: '.category-name' })).toBeVisible()
  fireEvent.change(screen.getByRole('combobox', { name: 'Язык' }), { target: { value: 'en' } })
  expect(screen.getByText('January 2027')).toBeVisible()
  expect(screen.queryByText('£1,250.50')).not.toBeInTheDocument()
  expect(document.querySelector('.forecast-amount')).toHaveTextContent(createLocale('en').formatMoney(1250.5))
  fireEvent.click(screen.getByText('View data as tables'))
  const table = screen.getByRole('table', { name: 'Monthly expenses' })
  expect(within(table).getByRole('cell', { name: 'November 2026' })).toBeVisible()
  expect(request).toHaveBeenCalledTimes(calls)
})
