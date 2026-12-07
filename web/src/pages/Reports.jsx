import { useState } from 'react'
import useResource from '../hooks/useResource.js'
import useMutation from '../hooks/useMutation.js'
import { ErrorMessage, ResourceState } from '../components/Feedback.jsx'
import { formatMoney } from '../format.js'
import { monthLabel, previousMonth, validMonth } from '../months.js'

export default function Reports() {
  const [lastClosedMonth] = useState(() => previousMonth(new Date().toISOString().slice(0, 7)))
  const [month, setMonth] = useState(lastClosedMonth)
  const [invalid, setInvalid] = useState('')
  const [message, setMessage] = useState('')
  const resource = useResource(`/reports/monthly/${month}`)
  const mutation = useMutation()
  const missing = resource.status === 'error' && resource.error.status === 404
  async function create() {
    const result = await mutation.run('/reports/monthly', { method: 'POST', body: { month } })
    if (result.ok) {
      setMessage(result.data.created > 0 ? 'Aruanne koostatud.' : 'Selle kuu aruanne on juba olemas.')
      resource.reload()
    }
  }
  return <>
    <div className="page-heading"><div><p className="eyebrow">Salvestatud kokkuvõtted</p><h1>Kuuaruanded</h1>
      <p>Tulud, kulud ja saldo lõpetatud kuu kohta.</p></div>
      <div className="field"><label htmlFor="report-month">Aruande kuu</label>
        <input id="report-month" type="month" value={month} max={lastClosedMonth} disabled={mutation.busy} onChange={event => {
          const value = event.target.value
          if (!validMonth(value) || value > lastClosedMonth) { setInvalid('Vali lõpetatud kuu.'); return }
          setMonth(value); setInvalid(''); setMessage(''); mutation.clearError()
        }} />
        {invalid && <p className="field-error" role="alert">{invalid}</p>}
      </div>
    </div>
    {message && <p className="success" role="status">{message}</p>}<ErrorMessage error={mutation.error} />
    {!missing && <ResourceState resource={resource} />}
    {missing && <section className="panel"><h2>{monthLabel(month)}</h2>
      <p className="empty">Selle kuu salvestatud aruannet veel pole.</p>
      <button disabled={mutation.busy} onClick={create}>{mutation.busy ? 'Koostan...' : 'Koosta aruanne'}</button>
    </section>}
    {resource.status === 'ready' && <section className="panel" aria-labelledby="report-title">
      <h2 id="report-title">{monthLabel(resource.data.month)}</h2>
      <div className="metrics report-metrics">
        <article className="metric"><p>Tulud</p><strong>{formatMoney(resource.data.income)}</strong></article>
        <article className="metric"><p>Kulud</p><strong>{formatMoney(resource.data.expenses)}</strong></article>
        <article className="metric highlight"><p>Saldo</p><strong>{formatMoney(resource.data.balance)}</strong></article>
      </div>
      <p className="intro">Koostatud {new Intl.DateTimeFormat('et-EE', { dateStyle: 'medium', timeStyle: 'short' }).format(new Date(resource.data.createdAtUtc))}.</p>
      <p className="notice">See on salvestatud aruanne. Hilisemad tehingumuudatused ei muuda selle summasid.</p>
    </section>}
  </>
}
