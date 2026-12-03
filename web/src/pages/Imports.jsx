import { useRef, useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router-dom'
import useMutation from '../hooks/useMutation.js'
import useImportStatus from '../hooks/useImportStatus.js'
import { ErrorMessage, ResourceState } from '../components/Feedback.jsx'

const labels = { Pending: 'Järjekorras', Processing: 'Töötlemisel', Completed: 'Lõpetatud', Failed: 'Ebaõnnestunud' }

export default function Imports() {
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
    <div className="page-heading"><div><p className="eyebrow">Andmete lisamine</p><h1>CSV import</h1>
      <p>Lisa tulud ja kulud CSV-failist ning jälgi töötlemise edenemist.</p></div></div>
    <section className="panel" aria-labelledby="upload-title"><h2 id="upload-title">Laadi fail üles</h2>
      <p>UTF-8, komaga eraldatud veerud: <code>date,amount,type,description</code>. Veerg <code>category</code> on valikuline.</p>
      <p>Kuupäev: <code>yyyy-MM-dd</code>, summa punktiga, liik <code>Income</code> või <code>Expense</code>. Kuni 2 MiB ja 10 000 andmerida.</p>
      <p>Kasuta olemasoleva <Link to="/categories">kategooria</Link> nime või jäta kategooria tühjaks ja lisa sobiv <Link to="/rules">reegel</Link>.</p>
      <p><a href="/sample-transactions.csv" download>Laadi alla näidisfail</a>. Näidis kasutab kategooriaid Toit, Transport ja Palk.</p>
      <form noValidate onSubmit={upload}><fieldset disabled={mutation.busy}>
        <div className="field"><label htmlFor="csv-file">CSV-fail</label>
          <input ref={fileInput} id="csv-file" type="file" accept=".csv,text/csv" onChange={event => {
            setFile(event.target.files[0] || null); setInvalid(''); mutation.clearError()
          }} aria-invalid={Boolean(invalid)} aria-describedby={invalid ? 'upload-error' : undefined} />
          {invalid && <p className="field-error" id="upload-error" role="alert">{invalid}</p>}</div>
        <ErrorMessage error={mutation.error} />
        <button type="submit">{mutation.busy ? 'Laadin üles...' : 'Impordi CSV'}</button>
      </fieldset></form>
    </section>
    {importId && <section className="panel" aria-labelledby="import-title"><h2 id="import-title">Impordi olek</h2>
      <ResourceState resource={resource} />
      {data && <>
        <p className="import-filename">{data.fileName}</p>
        <p role="status">{data.status === 'Completed' && data.failedRows > 0 ? 'Lõpetatud vigadega' : labels[data.status] || data.status}</p>
        <progress className="import-progress" aria-label="Impordi edenemine" max={data.totalRows || 1} value={data.processedRows} />
        <p>{data.processedRows} / {data.totalRows} rida töödeldud</p>
        <p>Lisatud tehinguid: {data.importedRows} · Vigaseid ridu: {data.failedRows}</p>
        {data.status === 'Pending' && <p className="notice">Fail ootab töötlemise järjekorras.</p>}
        {data.status === 'Failed' && <p className="error" role="alert">Import ebaõnnestus.</p>}
        {data.errors.length > 0 && <div className="table-scroll"><table><caption>Vigased read</caption>
          <thead><tr><th>Rida</th><th>Viga</th></tr></thead><tbody>{data.errors.map(error => <tr key={error.rowNumber}>
            <td>{error.rowNumber}</td><td>{error.message}</td></tr>)}</tbody></table></div>}
        {data.hasMoreErrors && <p className="hint">Näidatud on esimesed 50 viga.</p>}
      </>}
      <button className="secondary" disabled={resource.status === 'loading'} onClick={resource.reload}>Värskenda olekut</button>
    </section>}
  </>
}
