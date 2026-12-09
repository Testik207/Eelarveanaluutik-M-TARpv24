import { useI18n } from '../i18n/LanguageContext.js'
import { Link } from 'react-router-dom'
import useResource from '../hooks/useResource.js'
import { ResourceState } from './Feedback.jsx'
import SpendingCharts from './SpendingCharts.jsx'
import ExpenseForecast from './ExpenseForecast.jsx'

import { monthRange } from '../months.js'

export default function DashboardPanels({ month }) {
  const { t, formatMoney, formatDate } = useI18n()
  const analytics = useResource(`/analytics/spending?month=${month}`)
  const { from, to } = monthRange(month)
  const transactions = useResource(`/transactions?from=${from}&to=${to}&sortBy=date&sortDirection=desc&page=1&pageSize=5`)
  return <>
    <ResourceState resource={analytics} />
    {analytics.status === 'ready' && <SpendingCharts data={analytics.data} compact />}
    <div className="dashboard-bottom">
      <section className="panel recent-transactions" aria-labelledby="recent-title">
        <div className="panel-heading"><h2 id="recent-title">{t('Viimased tehingud')}</h2><Link to="/transactions">{t('Vaata kõiki')}</Link></div>
        <ResourceState resource={transactions} />
        {transactions.status === 'ready' && (transactions.data.items.length === 0 ? <p className="empty">{t('Selles kuus pole veel tehinguid.')}</p> :
          <div className="table-scroll"><table aria-label={t('Viimased tehingud')}><thead><tr><th>{t('Kuupäev')}</th><th>{t('Kirjeldus')}</th><th>{t('Kategooria')}</th><th className="align-right">{t('Summa')}</th></tr></thead>
            <tbody>{transactions.data.items.map(transaction => <tr key={transaction.id}>
              <td className="date-cell">{formatDate(transaction.date)}</td><td className="description">{transaction.description}</td>
              <td><span className="category-tag">{transaction.categoryName}</span></td>
              <td className={`amount align-right ${transaction.type === 'Income' ? 'income' : 'expense'}`}>{transaction.type === 'Income' ? '+' : '-'}{formatMoney(transaction.amount)}</td>
            </tr>)}</tbody></table></div>)}
      </section>
      <ExpenseForecast compact />
    </div>
  </>
}
