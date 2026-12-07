import { useState } from 'react'
import useResource from '../hooks/useResource.js'
import { ResourceState } from '../components/Feedback.jsx'
import SpendingCharts from '../components/SpendingCharts.jsx'
import ExpenseForecast from '../components/ExpenseForecast.jsx'
import { today } from '../format.js'
import { validMonth } from '../months.js'

export default function Analytics() {
  const [month, setMonth] = useState(() => today().slice(0, 7))
  const resource = useResource(`/analytics/spending?month=${month}`)
  return <>
    <div className="page-heading"><div><p className="eyebrow">Kulude ülevaade</p><h1>Analüüs</h1><p>Vaata, millele raha kulub ja kuidas kulud muutuvad.</p></div>
      <div className="field"><label htmlFor="analytics-month">Analüüsi kuu</label><input id="analytics-month" type="month" value={month}
        onChange={event => { if (validMonth(event.target.value)) setMonth(event.target.value) }} /></div>
    </div>
    <ResourceState resource={resource} />
    {resource.status === 'ready' && <SpendingCharts data={resource.data} />}
    <ExpenseForecast />
  </>
}
