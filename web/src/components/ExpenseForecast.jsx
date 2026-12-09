import { useI18n } from '../i18n/LanguageContext.js'
import { Link } from 'react-router-dom'
import useResource from '../hooks/useResource.js'
import { ResourceState } from './Feedback.jsx'

export default function ExpenseForecast({ compact = false }) {
  const { t, formatMoney, monthLabel } = useI18n()
  const resource = useResource('/analytics/forecast')
  const forecast = resource.data
  return <section className="panel forecast-panel" aria-labelledby="forecast-title">
    <h2 id="forecast-title">{t('Järgmise kuu kulude prognoos')}</h2>
    <ResourceState resource={resource} />
    {resource.status === 'ready' && <>
      <p className="eyebrow">{monthLabel(forecast.month)}</p>
      {forecast.amount === null ? <p className="notice">{t('Prognoosiks on vaja vähemalt {required} lõpetatud kuu tehinguajalugu. Andmetega lõpetatud kuid: {available}.', { required: forecast.requiredMonths, available: forecast.availableMonths })}</p> :
        <p className="forecast-amount">{formatMoney(forecast.amount)}</p>}
      <p className="intro">{compact ? t('Viimase 3 lõpetatud kuu keskmine.') : t('Prognoos on viimase kolme lõpetatud kalendrikuu keskmine kulu. Käimasolevat kuud ei arvestata. Kui mõnes kuus kulusid pole, arvestatakse selle kuu summaks 0.')}</p>
      {!compact && forecast.basis.length > 0 && <div className="table-scroll"><table><caption>{t('Prognoosi aluseks olevad kuud')}</caption>
        <thead><tr><th>{t('Kuu')}</th><th>{t('Kulud')}</th></tr></thead><tbody>{forecast.basis.map(month => <tr key={month.month}>
          <td>{monthLabel(month.month)}</td><td>{formatMoney(month.expenses)}</td></tr>)}</tbody></table></div>}
      {compact ? <Link className="forecast-link" to="/analytics">{t('Vaata arvutust')}</Link> : <button className="secondary" onClick={resource.reload}>{t('Uuenda prognoosi')}</button>}
    </>}
  </section>
}
