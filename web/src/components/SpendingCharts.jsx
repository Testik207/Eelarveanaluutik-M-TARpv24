import { useI18n } from '../i18n/LanguageContext.js'
import { useId } from 'react'
import { Area, AreaChart, CartesianGrid, ResponsiveContainer, Tooltip, XAxis, YAxis } from 'recharts'

function SpendingHistory({ months }) {
  const { t, formatMoney, axisMoney } = useI18n()
  const tooltipMoney = value => [formatMoney(Number(value)), t('Kulud')]
  const gradient = useId()
  if (months.every(month => month.expenses === 0)) return <p className="empty">{t('Selles ajavahemikus pole kulusid.')}</p>
  return <div className="chart-frame" style={{ height: 245 }} role="figure" aria-label={t('Kulude muutumine kuude kaupa')}>
    <ResponsiveContainer width="100%" height="100%" minWidth={0}>
      <AreaChart data={months} margin={{ top: 16, right: 12, left: -12, bottom: 4 }} accessibilityLayer>
        <defs><linearGradient id={gradient} x1="0" y1="0" x2="0" y2="1"><stop offset="0%" stopColor="#b8b8b8" stopOpacity={.3} /><stop offset="100%" stopColor="#b8b8b8" stopOpacity={.015} /></linearGradient></defs>
        <CartesianGrid vertical={false} stroke="#303030" strokeDasharray="3 5" />
        <XAxis dataKey="label" tick={{ fontSize: 10, fill: '#999' }} axisLine={false} tickLine={false} tickMargin={12} />
        <YAxis tickFormatter={axisMoney} tick={{ fontSize: 10, fill: '#999' }} width={60} axisLine={false} tickLine={false} domain={[0, 'auto']} />
        <Tooltip formatter={tooltipMoney} />
        <Area type="linear" dataKey="expenses" stroke="#c2c2c2" strokeWidth={1.7} fill={`url(#${gradient})`} dot={{ r: 3, stroke: '#ddd', strokeWidth: 1.5, fill: '#171717' }} activeDot={{ r: 4, fill: '#ddd' }} isAnimationActive={false} />
      </AreaChart>
    </ResponsiveContainer>
  </div>
}

function CategorySpending({ categories }) {
  const { t, formatMoney } = useI18n()
  if (categories.length === 0) return <p className="empty">{t('Valitud kuus pole kulusid.')}</p>
  const maximum = Math.max(...categories.map(category => category.expenses), 1)
  return <div className="category-chart" role="figure" aria-label={t('Kulud kategooriate kaupa')}><ul>
    {categories.map((category, index) => <li key={category.categoryId}>
      <span className="category-name" title={category.categoryName}>{category.categoryName}</span>
      <span className="category-track" aria-hidden="true"><span style={{ width: `${category.expenses / maximum * 100}%`, opacity: Math.max(.45, 1 - index * .1) }} /></span>
      <span className="category-value">{formatMoney(category.expenses)}</span>
    </li>)}
  </ul></div>
}

export default function SpendingCharts({ data, compact = false }) {
  const { t, formatMoney, monthLabel } = useI18n()
  const months = data.months.map(month => ({ ...month, label: monthLabel(month.month, true) }))
  return <>
    <div className={`analytics-grid${compact ? ' dashboard-charts' : ''}`}>
      <section className="panel history-panel"><h2>{t('Kulude muutumine')}</h2><p className="intro">{t('Viimased kuus kuud kuni valitud kuuni. Summad eurodes.')}</p>
        <SpendingHistory months={months} />
      </section>
      <section className="panel category-panel"><h2>{t('Kulud kategooriate kaupa')}</h2>
        <p className="intro">{t('{month} · Kokku {amount}', { month: monthLabel(data.month), amount: formatMoney(data.totalExpenses) })}</p>
        <CategorySpending categories={data.categories} />
      </section>
    </div>
    {!compact && <details className="panel chart-data"><summary>{t('Vaata andmeid tabelina')}</summary>
      <div className="table-scroll"><table><caption>{t('Kategooriate kulud')}</caption><thead><tr><th>{t('Kategooria')}</th><th>{t('Kulud')}</th></tr></thead>
        <tbody>{data.categories.map(category => <tr key={category.categoryId}><td>{category.categoryName}</td><td>{formatMoney(category.expenses)}</td></tr>)}</tbody></table></div>
      <div className="table-scroll"><table><caption>{t('Kulud kuude kaupa')}</caption><thead><tr><th>{t('Kuu')}</th><th>{t('Kulud')}</th></tr></thead>
        <tbody>{months.map(month => <tr key={month.month}><td>{monthLabel(month.month)}</td><td>{formatMoney(month.expenses)}</td></tr>)}</tbody></table></div>
    </details>}
  </>
}
