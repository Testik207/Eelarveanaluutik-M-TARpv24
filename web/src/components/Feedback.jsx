export function ErrorMessage({ error }) {
  if (!error) return null
  let message = 'Serveriga ei saa ühendust. Proovi uuesti.'
  if (error.status === 400) message = Object.values(error.errors || {}).flat().join(' ') || 'Kontrolli sisestatud andmeid.'
  if (error.status === 403) message = 'Sul puudub selle toimingu jaoks õigus.'
  if (error.status === 404) message = 'Kirjet ei leitud. Värskenda lehte.'
  if (error.status === 413) message = 'Fail on liiga suur. CSV suurus võib olla kuni 2 MiB.'
  if (error.status === 409) message = 'Kirjet ei saa salvestada või kustutada. Kontrolli nime ja kas kirje on kasutusel.'
  return <p className="error" role="alert">{message}</p>
}

export function ResourceState({ resource }) {
  if (resource.status === 'loading') return <p role="status">Laadin andmeid...</p>
  if (resource.status === 'error') return <div><ErrorMessage error={resource.error} />
    <button className="secondary" onClick={resource.reload}>Proovi uuesti</button></div>
  return null
}

export function ConfirmDelete({ name, busy, onConfirm, onCancel }) {
  return <div className="confirmation" role="alertdialog" aria-label="Kustutamise kinnitus">
    <p>Kas kustutada „{name}”?</p>
    <div className="actions"><button className="danger" disabled={busy} onClick={onConfirm}>Kustuta</button>
      <button className="secondary" disabled={busy} onClick={onCancel}>Loobu</button></div>
  </div>
}
