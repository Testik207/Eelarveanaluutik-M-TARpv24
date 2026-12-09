import { Link } from 'react-router-dom'
import useResource from '../hooks/useResource.js'
import { ResourceState } from './Feedback.jsx'
import { formatMoney } from '../format.js'
import { monthLabel } from '../months.js'

export default function ExpenseForecast({ compact = false }) {
  const resource = useResource('/analytics/forecast')
  const forecast = resource.data
  return <section className="panel forecast-panel" aria-labelledby="forecast-title">
    <h2 id="forecast-title">Järgmise kuu kulude prognoos</h2>
    <ResourceState resource={resource} />
    {resource.status === 'ready' && <>
      <p className="eyebrow">{monthLabel(forecast.month)}</p>
      {forecast.amount === null ? <p className="notice">Prognoosiks on vaja vähemalt {forecast.requiredMonths} lõpetatud kuu tehinguajalugu. Andmetega lõpetatud kuid: {forecast.availableMonths}.</p> :
        <p className="forecast-amount">{formatMoney(forecast.amount)}</p>}
      <p className="intro">{compact ? 'Viimase 3 lõpetatud kuu keskmine.' : <>Prognoos on viimase kolme lõpetatud kalendrikuu keskmine kulu. Käimasolevat kuud ei arvestata. Kui mõnes kuus kulusid pole, arvestatakse selle kuu summaks 0.</>}</p>
      {!compact && forecast.basis.length > 0 && <div className="table-scroll"><table><caption>Prognoosi aluseks olevad kuud</caption>
        <thead><tr><th>Kuu</th><th>Kulud</th></tr></thead><tbody>{forecast.basis.map(month => <tr key={month.month}>
          <td>{monthLabel(month.month)}</td><td>{formatMoney(month.expenses)}</td></tr>)}</tbody></table></div>}
      {compact ? <Link className="forecast-link" to="/analytics">Vaata arvutust</Link> : <button className="secondary" onClick={resource.reload}>Uuenda prognoosi</button>}
    </>}
  </section>
}
