import { useI18n } from '../i18n/LanguageContext.js'
import { lazy, Suspense, useState } from 'react'
import { Link } from 'react-router-dom'
import useResource from '../hooks/useResource.js'
import useMutation from '../hooks/useMutation.js'
import { ErrorMessage, ResourceState } from '../components/Feedback.jsx'
import { parseAmount, today } from '../format.js'
import Icon from '../components/Icon.jsx'

const DashboardPanels = lazy(() => import('../components/DashboardPanels.jsx'))

function BudgetForm({ month, amount, onSaved }) {
  const { t } = useI18n()
  const [value, setValue] = useState(amount === null ? '' : String(amount))
  const [invalid, setInvalid] = useState('')
  const mutation = useMutation()
  async function save(event) {
    event.preventDefault()
    const parsed = parseAmount(value, true)
    if (parsed === null) { setInvalid('Sisesta summa, mis on vähemalt 0 ja kuni kahe komakohaga.'); return }
    const result = await mutation.run(`/budgets/${month}`, { method: 'PUT', body: { amount: parsed } })
    if (result.ok) onSaved()
  }
  return <section className="panel"><h2>{t('Kuu kulude eelarve')}</h2>
    <form noValidate onSubmit={save}><fieldset className="inline-form" disabled={mutation.busy}>
      <div className="field"><label htmlFor="budget-amount">{t('Eelarve (EUR)')}</label>
        <input id="budget-amount" inputMode="decimal" value={value} onChange={event => { setValue(event.target.value); setInvalid('') }}
          aria-invalid={Boolean(invalid)} aria-describedby={invalid ? 'budget-error' : undefined} />
        {invalid && <p className="field-error" id="budget-error" role="alert">{t(invalid)}</p>}</div>
      <button type="submit">{mutation.busy ? t('Salvestan...') : t('Salvesta eelarve')}</button>
    </fieldset></form><ErrorMessage error={mutation.error} />
    <p className="intro">{t('Eelarve piirab kuu kulusid. Jääk näitab, kui palju saad veel kulutada.')}</p>
  </section>
}

export default function Dashboard() {
  const { t, formatMoney } = useI18n()
  const [month, setMonth] = useState(today().slice(0, 7))
  const [message, setMessage] = useState('')
  const resource = useResource(`/budgets/${month}/summary`)
  const summary = resource.data
  return <>
    <div className="page-heading dashboard-heading"><div><h1>{t('Ülevaade')}</h1></div>
      <div className="heading-actions"><div className="field"><label htmlFor="budget-month">{t('Kuu')}</label>
        <input id="budget-month" type="month" value={month} onChange={event => {
          if (/^(?!0000)\d{4}-(0[1-9]|1[0-2])$/.test(event.target.value)) { setMonth(event.target.value); setMessage('') }
        }} /></div>
      <Link className="button" to="/transactions"><Icon name="plus" />{t('Lisa tehing')}</Link></div>
    </div>
    {message && <p className="success" role="status">{t(message)}</p>}
    <ResourceState resource={resource} />
    {resource.status === 'ready' && <>
      <div className="metrics">
        <article className="metric"><p>{t('Tulud')}</p><strong>{formatMoney(summary.income)}</strong><small>{t('Selle kuu kogutulud')}</small></article>
        <article className="metric"><p>{t('Kulud')}</p><strong>{formatMoney(summary.expenses)}</strong><small>{t('Selle kuu kogukulud')}</small></article>
        <article className="metric"><p>{t('Saldo')}</p><strong>{formatMoney(summary.balance)}</strong><small>{t('Tulud miinus kulud')}</small></article>
        <article className="metric highlight"><p>{t('Eelarve jääk')}</p><strong>{summary.remainingBudget === null ? t('Määramata') : formatMoney(summary.remainingBudget)}</strong>
          <small>{summary.budgetAmount === null ? t('Määra kuu eelarve allpool') : t('Eelarve {amount}', { amount: formatMoney(summary.budgetAmount) })}</small>
          {summary.budgetAmount > 0 && <progress className="budget-progress" aria-label={t('Kasutatud eelarve')} max={summary.budgetAmount} value={Math.min(summary.expenses, summary.budgetAmount)} />}
        </article>
      </div>
      {summary.isOverBudget && <p className="warning" role="alert">{t('Oled selle kuu eelarvet ületanud {amount} võrra.', { amount: formatMoney(Math.abs(summary.remainingBudget)) })}</p>}
      {summary.income === 0 && summary.expenses === 0 && <p className="empty">{t('Selles kuus pole veel tehinguid.')} <Link to="/transactions">{t('Lisa esimene tehing.')}</Link></p>}
      <Suspense fallback={<p role="status">{t('Laadin ülevaadet...')}</p>}><DashboardPanels month={month} /></Suspense>
      <BudgetForm key={`${month}:${summary.budgetAmount}`} month={month} amount={summary.budgetAmount} onSaved={() => {
        setMessage('Eelarve salvestatud.'); resource.reload()
      }} />
    </>}
  </>
}
