import { useI18n } from '../i18n/LanguageContext.js'
import { useRef, useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router-dom'
import useMutation from '../hooks/useMutation.js'
import useImportStatus from '../hooks/useImportStatus.js'
import { ErrorMessage, ResourceState } from '../components/Feedback.jsx'

const labels = { Pending: 'Järjekorras', Processing: 'Töötlemisel', Completed: 'Lõpetatud', Failed: 'Ebaõnnestunud' }

export default function Imports() {
  const { t, apiMessage } = useI18n()
  const { importId } = useParams()
  const navigate = useNavigate()
  const resource = useImportStatus(importId)
  const mutation = useMutation()
  const [file, setFile] = useState(null)
  const [invalid, setInvalid] = useState('')
  const fileInput = useRef(null)
  const data = resource.data
  async function upload(event) {
    event.preventDefault()
    if (!file || !/\.csv$/i.test(file.name)) { setInvalid('Vali CSV-fail.'); return }
    if (file.size === 0 || file.size > 2 * 1024 * 1024) { setInvalid('Fail peab sisaldama andmeid ja olema kuni 2 MiB.'); return }
    const body = new FormData()
    body.append('file', file)
    const result = await mutation.run('/imports', { method: 'POST', body })
    if (result.ok) {
      setFile(null)
      fileInput.current.value = ''
      navigate(`/imports/${result.data.id}`)
    }
  }
  return <>
    <div className="page-heading"><div><p className="eyebrow">{t('Andmete lisamine')}</p><h1>{t('CSV import')}</h1>
      <p>{t('Lisa tulud ja kulud CSV-failist ning jälgi töötlemise edenemist.')}</p></div></div>
    <section className="panel" aria-labelledby="upload-title"><h2 id="upload-title">{t('Laadi fail üles')}</h2>
      <p>{t('UTF-8, komaga eraldatud veerud: ')}<code>date,amount,type,description</code>{t('. Veerg ')}<code>category</code>{t(' on valikuline.')}</p>
      <p>{t('Kuupäev: ')}<code>yyyy-MM-dd</code>{t(', summa punktiga, liik ')}<code>Income</code>{t(' või ')}<code>Expense</code>{t('. Kuni 2 MiB ja 10 000 andmerida.')}</p>
      <p>{t('Kasuta olemasoleva ')}<Link to="/categories">{t('kategooria')}</Link>{t(' nime või jäta kategooria tühjaks ja lisa sobiv ')}<Link to="/rules">{t('reegel')}</Link>.</p>
      <p><a href="/sample-transactions.csv" download>{t('Laadi alla näidisfail')}</a>{t('. Näidis kasutab kategooriaid Toit, Transport ja Palk.')}</p>
      <form noValidate onSubmit={upload}><fieldset disabled={mutation.busy}>
        <div className="field"><label htmlFor="csv-file">{t('CSV-fail')}</label>
          <input ref={fileInput} id="csv-file" type="file" accept=".csv,text/csv" onChange={event => {
            setFile(event.target.files[0] || null); setInvalid(''); mutation.clearError()
          }} aria-invalid={Boolean(invalid)} aria-describedby={invalid ? 'upload-error' : undefined} />
          {invalid && <p className="field-error" id="upload-error" role="alert">{t(invalid)}</p>}</div>
        <ErrorMessage error={mutation.error} />
        <button type="submit">{mutation.busy ? t('Laadin üles...') : t('Impordi CSV')}</button>
      </fieldset></form>
    </section>
    {importId && <section className="panel" aria-labelledby="import-title"><h2 id="import-title">{t('Impordi olek')}</h2>
      <ResourceState resource={resource} />
      {data && <>
        <p className="import-filename">{data.fileName}</p>
        <p role="status">{data.status === 'Completed' && data.failedRows > 0 ? t('Lõpetatud vigadega') : t(labels[data.status] || data.status)}</p>
        <progress className="import-progress" aria-label={t('Impordi edenemine')} max={data.totalRows || 1} value={data.processedRows} />
        <p>{t('{processed} / {total} rida töödeldud', { processed: data.processedRows, total: data.totalRows })}</p>
        <p>{t('Lisatud tehinguid: {imported} · Vigaseid ridu: {failed}', { imported: data.importedRows, failed: data.failedRows })}</p>
        {data.status === 'Pending' && <p className="notice">{t('Fail ootab töötlemise järjekorras.')}</p>}
        {data.status === 'Failed' && <p className="error" role="alert">{t('Import ebaõnnestus.')}</p>}
        {data.errors.length > 0 && <div className="table-scroll"><table><caption>{t('Vigased read')}</caption>
          <thead><tr><th>{t('Rida')}</th><th>{t('Viga')}</th></tr></thead><tbody>{data.errors.map(error => <tr key={error.rowNumber}>
            <td>{error.rowNumber}</td><td>{apiMessage(error.message)}</td></tr>)}</tbody></table></div>}
        {data.hasMoreErrors && <p className="hint">{t('Näidatud on esimesed 50 viga.')}</p>}
      </>}
      <button className="secondary" disabled={resource.status === 'loading'} onClick={resource.reload}>{t('Värskenda olekut')}</button>
    </section>}
  </>
}
