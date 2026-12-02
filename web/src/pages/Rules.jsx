import { useState } from 'react'
import { Link } from 'react-router-dom'
import useResource from '../hooks/useResource.js'
import useMutation from '../hooks/useMutation.js'
import { ConfirmDelete, ErrorMessage, ResourceState } from '../components/Feedback.jsx'

function RuleForm({ rule, categories, onSaved, onCancel }) {
  const [values, setValues] = useState(rule ? { ...rule, priority: String(rule.priority) } : { keyword: '', categoryId: '', priority: '0' })
  const [invalid, setInvalid] = useState('')
  const mutation = useMutation()
  function change(event) { setValues(current => ({ ...current, [event.target.name]: event.target.value })); setInvalid('') }
  async function save(event) {
    event.preventDefault()
    if (!values.keyword.trim() || values.keyword.trim().length > 120) { setInvalid('Märksõna peab olema 1-120 märki.'); return }
    if (!categories.some(category => category.id === values.categoryId)) { setInvalid('Vali kategooria.'); return }
    if (!/^\d+$/.test(values.priority) || Number(values.priority) > 1000) { setInvalid('Prioriteet peab olema täisarv 0-1000.'); return }
    const result = await mutation.run(rule ? `/category-rules/${rule.id}` : '/category-rules', {
      method: rule ? 'PUT' : 'POST', body: { keyword: values.keyword.trim(), categoryId: values.categoryId, priority: Number(values.priority) },
    })
    if (result.ok) onSaved()
  }
  return <section className="panel"><h2>{rule ? 'Muuda reeglit' : 'Lisa reegel'}</h2>
    {categories.length === 0 && <p className="notice">Lisa kõigepealt <Link to="/categories">kategooria</Link>.</p>}
    <form noValidate onSubmit={save}><fieldset disabled={mutation.busy || categories.length === 0}>
      <div className="field"><label htmlFor="rule-keyword">Märksõna</label><input id="rule-keyword" name="keyword" value={values.keyword} maxLength={120} onChange={change} /></div>
      <div className="field"><label htmlFor="rule-category">Kategooria</label><select id="rule-category" name="categoryId" value={values.categoryId} onChange={change}>
        <option value="">Vali kategooria</option>{categories.map(category => <option key={category.id} value={category.id}>{category.name}</option>)}</select></div>
      <div className="field"><label htmlFor="rule-priority">Prioriteet</label><input id="rule-priority" name="priority" inputMode="numeric" value={values.priority} onChange={change} /></div>
      {invalid && <p className="error" role="alert">{invalid}</p>}<ErrorMessage error={mutation.error} />
      <div className="actions"><button type="submit">{mutation.busy ? 'Salvestan...' : 'Salvesta reegel'}</button>
        {rule && <button className="secondary" type="button" onClick={onCancel}>Loobu</button>}</div>
    </fieldset></form>
  </section>
}

function RulePreview({ version }) {
  const [description, setDescription] = useState('')
  const [preview, setPreview] = useState(null)
  const [invalid, setInvalid] = useState('')
  const mutation = useMutation()
  async function match(event) {
    event.preventDefault()
    if (!description.trim() || description.trim().length > 500) { setInvalid('Kirjeldus peab olema 1-500 märki.'); return }
    setPreview(null)
    const result = await mutation.run('/category-rules/match', { method: 'POST', body: { description: description.trim() } })
    if (result.ok) setPreview({ description, version, match: result.data })
  }
  return <section className="panel"><h2>Proovi reegleid</h2>
    <form noValidate onSubmit={match}><fieldset className="inline-form" disabled={mutation.busy}>
      <div className="field"><label htmlFor="rule-description">Tehingu kirjeldus</label><input id="rule-description" maxLength={500} value={description}
        onChange={event => { setDescription(event.target.value); setPreview(null); setInvalid('') }} placeholder="Näiteks Rimi Tallinn" /></div>
      <button type="submit">{mutation.busy ? 'Kontrollin...' : 'Leia kategooria'}</button>
    </fieldset></form>
    {invalid && <p className="error" role="alert">{invalid}</p>}<ErrorMessage error={mutation.error} />
    {preview && preview.description === description && preview.version === version && <p className="notice" role="status">
      {preview.match ? `Leitud kategooria: ${preview.match.categoryName}` : 'Sobivat reeglit ei leitud.'}</p>}
  </section>
}

export default function Rules() {
  const categories = useResource('/categories')
  const resource = useResource('/category-rules')
  const mutation = useMutation()
  const [editing, setEditing] = useState(null)
  const [version, setVersion] = useState(0)
  const [deleting, setDeleting] = useState(null)
  const [message, setMessage] = useState('')
  function edit(rule) { setEditing(rule); setVersion(value => value + 1); mutation.clearError() }
  function saved() { edit(null); setMessage('Reegel salvestatud.'); resource.reload() }
  async function remove() {
    const result = await mutation.run(`/category-rules/${deleting.id}`, { method: 'DELETE' })
    if (result.ok) {
      if (editing?.id === deleting.id) edit(null)
      else setVersion(value => value + 1)
      setDeleting(null); setMessage('Reegel kustutatud.'); resource.reload()
    }
  }
  return <>
    <div className="page-heading"><div><p className="eyebrow">Kategoriseerimine</p><h1>Kategooriareeglid</h1>
      <p>Seo kirjelduses olev märksõna kategooriaga, näiteks Rimi ja Toit.</p></div></div>
    <p className="notice">Suur- ja väiketähtedel vahet ei tehta. Võidab suurem prioriteet. Võrdse prioriteedi korral võidab pikem märksõna.</p>
    {message && <p className="success" role="status">{message}</p>}<ErrorMessage error={mutation.error} />
    <ResourceState resource={categories} />
    <div className="split"><section className="panel" aria-label="Reeglite loend"><h2>Minu reeglid</h2>
      <ResourceState resource={resource} />
      {resource.status === 'ready' && (resource.data.length === 0 ? <p className="empty">Reegleid veel pole. Lisa esimene reegel.</p> :
        <ul className="item-list">{resource.data.map(rule => <li key={rule.id}><div className="item-row">
          <div><strong>{rule.keyword} → {rule.categoryName}</strong><p>Prioriteet: {rule.priority}</p></div>
          <div className="actions"><button className="secondary" disabled={mutation.busy} aria-label={`Muuda ${rule.keyword}`} onClick={() => edit(rule)}>Muuda</button>
            <button className="secondary" disabled={mutation.busy} aria-label={`Kustuta ${rule.keyword}`} onClick={() => { setDeleting(rule); mutation.clearError() }}>Kustuta</button></div>
        </div>{deleting?.id === rule.id && <ConfirmDelete name={rule.keyword} busy={mutation.busy} onConfirm={remove} onCancel={() => setDeleting(null)} />}</li>)}</ul>)}
    </section>{categories.status === 'ready' && <RuleForm key={version} rule={editing} categories={categories.data} onSaved={saved} onCancel={() => edit(null)} />}</div>
    <RulePreview version={version} />
  </>
}
