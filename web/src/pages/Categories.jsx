import { useI18n } from '../i18n/LanguageContext.js'
import { useState } from 'react'
import useResource from '../hooks/useResource.js'
import useMutation from '../hooks/useMutation.js'
import { ConfirmDelete, ErrorMessage, ResourceState } from '../components/Feedback.jsx'

export default function Categories() {
  const { t } = useI18n()
  const resource = useResource('/categories')
  const mutation = useMutation()
  const [editing, setEditing] = useState(null)
  const [name, setName] = useState('')
  const [invalid, setInvalid] = useState('')
  const [deleting, setDeleting] = useState(null)
  const [message, setMessage] = useState('')

  function edit(category) {
    setEditing(category?.id || null)
    setName(category?.name || '')
    setInvalid('')
    setDeleting(null)
    mutation.clearError()
  }
  async function save(event) {
    event.preventDefault()
    if (!name.trim() || name.trim().length > 80) { setInvalid('Nimi peab olema 1-80 märki.'); return }
    const result = await mutation.run(editing ? `/categories/${editing}` : '/categories', {
      method: editing ? 'PUT' : 'POST', body: { name: name.trim() },
    })
    if (result.ok) {
      edit(null)
      setMessage('Kategooria salvestatud.')
      resource.reload()
    }
  }
  async function remove() {
    const result = await mutation.run(`/categories/${deleting.id}`, { method: 'DELETE' })
    if (result.ok) {
      if (editing === deleting.id) edit(null)
      setDeleting(null)
      setMessage('Kategooria kustutatud.')
      resource.reload()
    }
  }
  return <>
    <div className="page-heading"><div><p className="eyebrow">{t('Seaded')}</p><h1>{t('Kategooriad')}</h1>
      <p>{t('Jaga oma tulud ja kulud sobivatesse kategooriatesse.')}</p></div></div>
    {message && <p className="success" role="status">{t(message)}</p>}
    <ErrorMessage error={mutation.error} />
    <div className="split"><section className="panel" aria-label={t('Kategooriate loend')}>
      <h2>{t('Minu kategooriad')}</h2><ResourceState resource={resource} />
      {resource.status === 'ready' && (resource.data.length === 0 ? <p className="empty">{t('Kategooriaid veel pole. Lisa esimene kategooria.')}</p> :
        <ul className="item-list">{resource.data.map(category => <li key={category.id}>
          <div className="item-row"><strong>{category.name}</strong><div className="actions">
            <button className="secondary" disabled={mutation.busy} aria-label={t('Muuda {name}', { name: category.name })} onClick={() => edit(category)}>{t('Muuda')}</button>
            <button className="secondary" disabled={mutation.busy} aria-label={t('Kustuta {name}', { name: category.name })} onClick={() => { setDeleting(category); mutation.clearError() }}>{t('Kustuta')}</button>
          </div></div>
          {deleting?.id === category.id && <ConfirmDelete name={category.name} busy={mutation.busy} onConfirm={remove} onCancel={() => setDeleting(null)} />}
        </li>)}</ul>)}
    </section><section className="panel"><h2>{editing ? t('Muuda kategooriat') : t('Lisa kategooria')}</h2>
      <form noValidate onSubmit={save}><fieldset disabled={mutation.busy}>
        <div className="field"><label htmlFor="category-name">{t('Nimi')}</label>
          <input id="category-name" value={name} onChange={event => { setName(event.target.value); setInvalid('') }}
            maxLength={80} aria-invalid={Boolean(invalid)} aria-describedby={invalid ? 'category-error' : undefined} />
          {invalid && <p id="category-error" className="field-error" role="alert">{t(invalid)}</p>}</div>
        <div className="actions"><button type="submit">{mutation.busy ? t('Salvestan...') : t('Salvesta kategooria')}</button>
          {editing && <button className="secondary" type="button" onClick={() => edit(null)}>{t('Loobu')}</button>}</div>
      </fieldset></form>
      <p className="intro">{t('Kasutusel oleva kategooria kustutamiseks muuda esmalt sellega seotud tehinguid ja reegleid.')}</p>
    </section></div>
  </>
}
