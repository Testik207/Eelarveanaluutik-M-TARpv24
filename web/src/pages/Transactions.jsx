import { useState } from 'react'
import useResource from '../hooks/useResource.js'
import useMutation from '../hooks/useMutation.js'
import { ConfirmDelete, ErrorMessage, ResourceState } from '../components/Feedback.jsx'
import { formatMoney, validDate } from '../format.js'
import TransactionForm from './TransactionForm.jsx'

const defaults = { from: '', to: '', category: '', search: '', sortBy: 'date', sortDirection: 'desc', pageSize: '10', page: 1 }

export default function Transactions() {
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
    <div className="page-heading"><div><p className="eyebrow">Tulud ja kulud</p><h1>Tehingud</h1><p>Lisa tehinguid ja leia vajalikud kirjed.</p></div></div>
    {message && <p className="success" role="status">{message}</p>}
    <ResourceState resource={categories} />
    {categories.status === 'ready' && <>
      <TransactionForm key={formVersion} transaction={editing} categories={categories.data} onCancel={() => edit(null)} onSaved={() => {
        edit(null); setMessage('Tehing salvestatud.'); resource.reload()
      }} />
      <section className="panel" aria-labelledby="filter-title"><h2 id="filter-title">Filtrid ja sortimine</h2>
        <form noValidate onSubmit={apply}><div className="form-grid">
          <div className="field"><label htmlFor="filter-from">Alates</label><input id="filter-from" name="from" type="date" value={draft.from} onChange={change} /></div>
          <div className="field"><label htmlFor="filter-to">Kuni</label><input id="filter-to" name="to" type="date" value={draft.to} onChange={change} /></div>
          <div className="field"><label htmlFor="filter-category">Kategooria filter</label><select id="filter-category" name="category" value={draft.category} onChange={change}>
            <option value="">Kõik kategooriad</option>{categories.data.map(category => <option key={category.id} value={category.id}>{category.name}</option>)}</select></div>
          <div className="field"><label htmlFor="filter-search">Otsi kirjeldusest</label><input id="filter-search" name="search" value={draft.search} maxLength={200} onChange={change} /></div>
          <div className="field"><label htmlFor="filter-sort">Sordi</label><select id="filter-sort" name="sortBy" value={draft.sortBy} onChange={change}>
            <option value="date">Kuupäev</option><option value="amount">Summa</option><option value="description">Kirjeldus</option></select></div>
          <div className="field"><label htmlFor="filter-direction">Järjestus</label><select id="filter-direction" name="sortDirection" value={draft.sortDirection} onChange={change}>
            <option value="desc">Kahanev</option><option value="asc">Kasvav</option></select></div>
          <div className="field"><label htmlFor="filter-page-size">Kirjeid lehel</label><select id="filter-page-size" name="pageSize" value={draft.pageSize} onChange={change}>
            <option value="10">10</option><option value="20">20</option><option value="50">50</option></select></div>
        </div>{invalid && <p className="error" role="alert">{invalid}</p>}
          <div className="actions"><button type="submit">Rakenda filtrid</button><button className="secondary" type="button" onClick={() => {
            setDraft(defaults); setQuery(defaults); setInvalid(''); setDeleting(null)
          }}>Tühjenda filtrid</button></div>
        </form>
      </section>
    </>}
    <section className="panel" aria-label="Tehingute loend"><h2>Minu tehingud</h2><ErrorMessage error={mutation.error} />
      {deleting && <ConfirmDelete name={deleting.description} busy={mutation.busy} onConfirm={remove} onCancel={() => setDeleting(null)} />}
      <ResourceState resource={resource} />
      {resource.status === 'ready' && <>
        {result.items.length === 0 ? <p className="empty">Tehinguid ei leitud. Lisa tehing või muuda filtreid.</p> :
          <div className="table-scroll"><table><thead><tr><th>Kuupäev</th><th>Kirjeldus</th><th>Kategooria</th><th>Liik</th><th>Summa</th><th>Tegevused</th></tr></thead>
            <tbody>{result.items.map(transaction => <tr key={transaction.id}><td>{transaction.date.split('-').reverse().join('.')}</td>
              <td className="description">{transaction.description}</td><td>{transaction.categoryName}</td><td>{transaction.type === 'Income' ? 'Tulu' : 'Kulu'}</td>
              <td className={`amount ${transaction.type === 'Income' ? 'income' : 'expense'}`}>{transaction.type === 'Income' ? '+' : '-'}{formatMoney(transaction.amount)}</td>
              <td><div className="actions"><button className="secondary" disabled={mutation.busy} aria-label={`Muuda ${transaction.description}`} onClick={() => edit(transaction)}>Muuda</button>
                <button className="secondary" disabled={mutation.busy} aria-label={`Kustuta ${transaction.description}`} onClick={() => { setDeleting(transaction); mutation.clearError() }}>Kustuta</button></div></td>
            </tr>)}</tbody></table></div>}
        <div className="pagination"><p>{result.totalCount} kirjet · Leht {result.page} / {Math.max(1, result.totalPages)}</p><div className="actions">
          <button className="secondary" disabled={query.page <= 1} onClick={() => setQuery(current => ({ ...current, page: current.page - 1 }))}>Eelmine</button>
          <button className="secondary" disabled={query.page >= result.totalPages} onClick={() => setQuery(current => ({ ...current, page: current.page + 1 }))}>Järgmine</button>
        </div></div>
      </>}
    </section>
  </>
}
