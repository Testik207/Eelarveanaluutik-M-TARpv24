import { Bar, BarChart, CartesianGrid, Line, LineChart, ResponsiveContainer, Tooltip, XAxis, YAxis } from 'recharts'
import { formatMoney } from '../format.js'
import { monthLabel } from '../months.js'

const axisMoney = value => new Intl.NumberFormat('et-EE', { notation: 'compact', maximumFractionDigits: 1 }).format(value)
const tooltipMoney = value => [formatMoney(Number(value)), 'Kulud']

export default function SpendingCharts({ data }) {
  const months = data.months.map(month => ({ ...month, label: monthLabel(month.month, true) }))
  return <>
    <div className="analytics-grid">
      <section className="panel"><h2>Kulud kategooriate kaupa</h2>
        <p className="intro">{monthLabel(data.month)} · Kokku {formatMoney(data.totalExpenses)}</p>
        {data.categories.length === 0 ? <p className="empty">Valitud kuus pole kulusid.</p> :
          <div className="chart-scroll" role="figure" aria-label="Kulud kategooriate kaupa">
            <div className="chart-frame" style={{ height: Math.max(240, data.categories.length * 42) }}>
              <ResponsiveContainer width="100%" height="100%" minWidth={0}>
                <BarChart data={data.categories} layout="vertical" margin={{ top: 8, right: 16, left: 0, bottom: 8 }} accessibilityLayer>
                  <CartesianGrid horizontal={false} stroke="#e8eeea" />
                  <XAxis type="number" tickFormatter={axisMoney} tick={{ fontSize: 11 }} />
                  <YAxis type="category" dataKey="categoryName" width={100} tick={{ fontSize: 11 }} tickFormatter={name => name.length > 16 ? name.slice(0, 15) + '…' : name} />
                  <Tooltip formatter={tooltipMoney} />
                  <Bar dataKey="expenses" fill="#216c61" radius={[0, 4, 4, 0]} isAnimationActive={false} />
                </BarChart>
              </ResponsiveContainer>
            </div>
          </div>}
      </section>
      <section className="panel"><h2>Kulude muutumine</h2><p className="intro">Viimased kuus kuud kuni valitud kuuni. Summad eurodes.</p>
        {months.every(month => month.expenses === 0) ? <p className="empty">Selles ajavahemikus pole kulusid.</p> :
          <div className="chart-frame" style={{ height: 280 }} role="figure" aria-label="Kulude muutumine kuude kaupa">
            <ResponsiveContainer width="100%" height="100%" minWidth={0}>
              <LineChart data={months} margin={{ top: 12, right: 16, left: -12, bottom: 8 }} accessibilityLayer>
                <CartesianGrid vertical={false} stroke="#e8eeea" />
                <XAxis dataKey="label" tick={{ fontSize: 10 }} />
                <YAxis tickFormatter={axisMoney} tick={{ fontSize: 11 }} width={60} domain={[0, 'auto']} />
                <Tooltip formatter={tooltipMoney} />
                <Line type="linear" dataKey="expenses" stroke="#216c61" strokeWidth={3} dot={{ r: 4 }} activeDot={{ r: 6 }} isAnimationActive={false} />
              </LineChart>
            </ResponsiveContainer>
          </div>}
      </section>
    </div>
    <details className="panel chart-data"><summary>Vaata andmeid tabelina</summary>
      <div className="table-scroll"><table><caption>Kategooriate kulud</caption><thead><tr><th>Kategooria</th><th>Kulud</th></tr></thead>
        <tbody>{data.categories.map(category => <tr key={category.categoryId}><td>{category.categoryName}</td><td>{formatMoney(category.expenses)}</td></tr>)}</tbody></table></div>
      <div className="table-scroll"><table><caption>Kulud kuude kaupa</caption><thead><tr><th>Kuu</th><th>Kulud</th></tr></thead>
        <tbody>{months.map(month => <tr key={month.month}><td>{monthLabel(month.month)}</td><td>{formatMoney(month.expenses)}</td></tr>)}</tbody></table></div>
    </details>
  </>
}
