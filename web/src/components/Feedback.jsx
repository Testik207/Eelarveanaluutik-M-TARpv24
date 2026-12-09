import { useI18n } from '../i18n/LanguageContext.js'
export function ErrorMessage({ error }) {
  const { t, apiMessage } = useI18n()
  if (!error) return null
  let message = 'Serveriga ei saa ühendust. Proovi uuesti.'
  if (error.status === 400) message = Object.values(error.errors || {}).flat().map(item => apiMessage(item)).join(' ') || 'Kontrolli sisestatud andmeid.'
  if (error.status === 403) message = 'Sul puudub selle toimingu jaoks õigus.'
  if (error.status === 404) message = 'Kirjet ei leitud. Värskenda lehte.'
  if (error.status === 413) message = 'Fail on liiga suur. CSV suurus võib olla kuni 2 MiB.'
  if (error.status === 409) message = 'Kirjet ei saa salvestada või kustutada. Kontrolli nime ja kas kirje on kasutusel.'
  return <p className="error" role="alert">{t(message)}</p>
}

export function ResourceState({ resource }) {
  const { t } = useI18n()
  if (resource.status === 'loading') return <p role="status">{t('Laadin andmeid...')}</p>
  if (resource.status === 'error') return <div><ErrorMessage error={resource.error} />
    <button className="secondary" onClick={resource.reload}>{t('Proovi uuesti')}</button></div>
  return null
}

export function ConfirmDelete({ name, busy, onConfirm, onCancel }) {
  const { t } = useI18n()
  return <div className="confirmation" role="alertdialog" aria-label={t('Kustutamise kinnitus')}>
    <p>{t('Kas kustutada „{name}”?', { name })}</p>
    <div className="actions"><button className="danger" disabled={busy} onClick={onConfirm}>{t('Kustuta')}</button>
      <button className="secondary" disabled={busy} onClick={onCancel}>{t('Loobu')}</button></div>
  </div>
}
