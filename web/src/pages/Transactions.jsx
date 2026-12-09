import { useI18n } from '../i18n/LanguageContext.js'
import { useState } from 'react'
import useResource from '../hooks/useResource.js'
import useMutation from '../hooks/useMutation.js'
import { ConfirmDelete, ErrorMessage, ResourceState } from '../components/Feedback.jsx'
import { validDate } from '../format.js'
import TransactionForm from './TransactionForm.jsx'

const defaults = { from: '', to: '', category: '', search: '', sortBy: 'date', sortDirection: 'desc', pageSize: '10', page: 1 }

export default function Transactions() {
  const { t, formatMoney, formatDate } = useI18n()
  const categories = useResource('/categories')
  const [query, setQuery] = useState(defaults)
  const [draft, setDraft] = useState(defaults)
  const [invalid, setInvalid] = useState('')
  const [editing, setEditing] = useState(null)
  const [formVersion, setFormVersion] = useState(0)
  const [deleting, setDeleting] = useState(null)
  const [message, setMessage] = useState('')
  const mutation = useMutation()
  const params = new URLSearchParams(Object.entries(query).filter(([, value]) => value !== ''))
  const resource = useResource(`/transactions?${params}`)
  const result = resource.data
  function change(event) { setDraft(current => ({ ...current, [event.target.name]: event.target.value })); setInvalid('') }
  function apply(event) {
    event.preventDefault()
    if ((draft.from && !validDate(draft.from)) || (draft.to && !validDate(draft.to)) || (draft.from && draft.to && draft.from > draft.to)) {
      setInvalid('Kontrolli kuupäevi. Algus ei tohi olla lõpust hilisem.'); return
    }
    setQuery({ ...draft, search: draft.search.trim(), page: 1 })
    setDeleting(null)
  }
  function edit(transaction) {
    setEditing(transaction)
    setFormVersion(value => value + 1)
    setDeleting(null)
    mutation.clearError()
  }
  async function remove() {
    const deletedId = deleting.id
    const response = await mutation.run(`/transactions/${deletedId}`, { method: 'DELETE' })
    if (response.ok) {
      if (editing?.id === deletedId) edit(null)
      setDeleting(null)
      setMessage('Tehing kustutatud.')
      if (result?.items.length === 1 && query.page > 1) setQuery(current => ({ ...current, page: current.page - 1 }))
      else resource.reload()
    }
  }
  return <>
    <div className="page-heading"><div><p className="eyebrow">{t('Tulud ja kulud')}</p><h1>{t('Tehingud')}</h1><p>{t('Lisa tehinguid ja leia vajalikud kirjed.')}</p></div></div>
    {message && <p className="success" role="status">{t(message)}</p>}
    <ResourceState resource={categories} />
    {categories.status === 'ready' && <>
      <TransactionForm key={formVersion} transaction={editing} categories={categories.data} onCancel={() => edit(null)} onSaved={() => {
        edit(null); setMessage('Tehing salvestatud.'); resource.reload()
      }} />
      <section className="panel" aria-labelledby="filter-title"><h2 id="filter-title">{t('Filtrid ja sortimine')}</h2>
        <form noValidate onSubmit={apply}><div className="form-grid">
          <div className="field"><label htmlFor="filter-from">{t('Alates')}</label><input id="filter-from" name="from" type="date" value={draft.from} onChange={change} /></div>
          <div className="field"><label htmlFor="filter-to">{t('Kuni')}</label><input id="filter-to" name="to" type="date" value={draft.to} onChange={change} /></div>
          <div className="field"><label htmlFor="filter-category">{t('Kategooria filter')}</label><select id="filter-category" name="category" value={draft.category} onChange={change}>
            <option value="">{t('Kõik kategooriad')}</option>{categories.data.map(category => <option key={category.id} value={category.id}>{category.name}</option>)}</select></div>
          <div className="field"><label htmlFor="filter-search">{t('Otsi kirjeldusest')}</label><input id="filter-search" name="search" value={draft.search} maxLength={200} onChange={change} /></div>
          <div className="field"><label htmlFor="filter-sort">{t('Sordi')}</label><select id="filter-sort" name="sortBy" value={draft.sortBy} onChange={change}>
            <option value="date">{t('Kuupäev')}</option><option value="amount">{t('Summa')}</option><option value="description">{t('Kirjeldus')}</option></select></div>
          <div className="field"><label htmlFor="filter-direction">{t('Järjestus')}</label><select id="filter-direction" name="sortDirection" value={draft.sortDirection} onChange={change}>
            <option value="desc">{t('Kahanev')}</option><option value="asc">{t('Kasvav')}</option></select></div>
          <div className="field"><label htmlFor="filter-page-size">{t('Kirjeid lehel')}</label><select id="filter-page-size" name="pageSize" value={draft.pageSize} onChange={change}>
            <option value="10">10</option><option value="20">20</option><option value="50">50</option></select></div>
        </div>{invalid && <p className="error" role="alert">{t(invalid)}</p>}
          <div className="actions"><button type="submit">{t('Rakenda filtrid')}</button><button className="secondary" type="button" onClick={() => {
            setDraft(defaults); setQuery(defaults); setInvalid(''); setDeleting(null)
          }}>{t('Tühjenda filtrid')}</button></div>
        </form>
      </section>
    </>}
    <section className="panel" aria-label={t('Tehingute loend')}><h2>{t('Minu tehingud')}</h2><ErrorMessage error={mutation.error} />
      {deleting && <ConfirmDelete name={deleting.description} busy={mutation.busy} onConfirm={remove} onCancel={() => setDeleting(null)} />}
      <ResourceState resource={resource} />
      {resource.status === 'ready' && <>
        {result.items.length === 0 ? <p className="empty">{t('Tehinguid ei leitud. Lisa tehing või muuda filtreid.')}</p> :
          <div className="table-scroll"><table><thead><tr><th>{t('Kuupäev')}</th><th>{t('Kirjeldus')}</th><th>{t('Kategooria')}</th><th>{t('Liik')}</th><th>{t('Summa')}</th><th>{t('Tegevused')}</th></tr></thead>
            <tbody>{result.items.map(transaction => <tr key={transaction.id}><td>{formatDate(transaction.date)}</td>
              <td className="description">{transaction.description}</td><td>{transaction.categoryName}</td><td>{transaction.type === 'Income' ? t('Tulu') : t('Kulu')}</td>
              <td className={`amount ${transaction.type === 'Income' ? 'income' : 'expense'}`}>{transaction.type === 'Income' ? '+' : '-'}{formatMoney(transaction.amount)}</td>
              <td><div className="actions"><button className="secondary" disabled={mutation.busy} aria-label={t('Muuda {name}', { name: transaction.description })} onClick={() => edit(transaction)}>{t('Muuda')}</button>
                <button className="secondary" disabled={mutation.busy} aria-label={t('Kustuta {name}', { name: transaction.description })} onClick={() => { setDeleting(transaction); mutation.clearError() }}>{t('Kustuta')}</button></div></td>
            </tr>)}</tbody></table></div>}
        <div className="pagination"><p>{t('{count} kirjet · Leht {page} / {total}', { count: result.totalCount, page: result.page, total: Math.max(1, result.totalPages) })}</p><div className="actions">
          <button className="secondary" disabled={query.page <= 1} onClick={() => setQuery(current => ({ ...current, page: current.page - 1 }))}>{t('Eelmine')}</button>
          <button className="secondary" disabled={query.page >= result.totalPages} onClick={() => setQuery(current => ({ ...current, page: current.page + 1 }))}>{t('Järgmine')}</button>
        </div></div>
      </>}
    </section>
  </>
}
