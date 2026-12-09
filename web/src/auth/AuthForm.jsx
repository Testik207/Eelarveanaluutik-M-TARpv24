import { useI18n } from '../i18n/LanguageContext.js'
import { useEffect, useRef, useState } from 'react'
import { Link } from 'react-router-dom'
import { useAuth } from './AuthContext.js'

export default function AuthForm({ mode }) {
  const { t, apiMessage } = useI18n()
  const registration = mode === 'register'
  const { login, register, notice } = useAuth()
  const [values, setValues] = useState({ email: '', displayName: '', password: '', confirmPassword: '' })
  const [errors, setErrors] = useState({})
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const pending = useRef(null)
  useEffect(() => () => pending.current?.abort(), [])

  function change(event) {
    const { name, value } = event.target
    setValues(current => ({ ...current, [name]: value }))
    setErrors(current => ({ ...current, [name]: '' }))
    setError('')
  }

  async function submit(event) {
    event.preventDefault()
    if (busy) return
    const invalid = {}
    if (!/^[^\s@]+@[^\s@]+$/.test(values.email.trim()) || values.email.trim().length > 254)
      invalid.email = 'Sisesta korrektne e-posti aadress.'
    if (registration && (!values.displayName.trim() || values.displayName.trim().length > 100))
      invalid.displayName = 'Nimi peab olema 1-100 märki.'
    if (!values.password || values.password.length > 128 || (registration && values.password.length < 8))
      invalid.password = registration ? 'Parool peab olema 8-128 märki.' : 'Sisesta parool (kuni 128 märki).'
    if (registration && values.password !== values.confirmPassword)
      invalid.confirmPassword = 'Paroolid ei kattu.'
    setErrors(invalid)
    setError('')
    if (Object.keys(invalid).length) return
    pending.current?.abort()
    const controller = new AbortController()
    pending.current = controller
    setBusy(true)
    try {
      const payload = { email: values.email.trim(), password: values.password }
      if (registration) payload.displayName = values.displayName.trim()
      await (registration ? register : login)(payload, controller.signal)
    } catch (problem) {
      if (controller.signal.aborted) return
      if (problem.status === 401) setError('Vale e-post või parool.')
      else if (problem.status === 409) setError('Selle e-postiga konto on juba olemas.')
      else if (problem.status === 400) {
        const fields = {}
        for (const [name, messages] of Object.entries(problem.errors)) {
          const field = name.charAt(0).toLowerCase() + name.slice(1)
          if (['email', 'displayName', 'password'].includes(field)) fields[field] = messages
        }
        setErrors(fields)
        setError('Kontrolli sisestatud andmeid.')
      } else setError('Serveriga ei saa ühendust. Proovi uuesti.')
    } finally {
      if (!controller.signal.aborted) setBusy(false)
    }
  }

  function field(name, label, type, autoComplete) {
    return <div className="field">
      <label htmlFor={name}>{t(label)}</label>
      <input id={name} name={name} type={type} autoComplete={autoComplete}
        value={values[name]} onChange={change} disabled={busy}
        aria-invalid={Boolean(errors[name])} aria-describedby={errors[name] ? `${name}-error` : undefined} />
      {errors[name] && <p className="field-error" id={`${name}-error`}>{Array.isArray(errors[name]) ? errors[name].map(item => apiMessage(item)).join(' ') : t(errors[name])}</p>}
    </div>
  }

  return <section className="card auth-card" aria-labelledby="form-title">
    <p className="eyebrow">{t('Isiklik eelarve')}</p>
    <h1 id="form-title">{registration ? t('Loo konto') : t('Tere tulemast')}</h1>
    <p className="intro">{registration ? t('Alusta oma tulude ja kulude jälgimist.') : t('Logi sisse, et oma eelarvet vaadata.')}</p>
    {notice && <p className="notice" role="status">{t(notice)}</p>}
    <form noValidate onSubmit={submit}>
      {registration && field('displayName', 'Nimi', 'text', 'name')}
      {field('email', 'E-post', 'email', 'email')}
      {field('password', 'Parool', 'password', registration ? 'new-password' : 'current-password')}
      {registration && field('confirmPassword', 'Parool uuesti', 'password', 'new-password')}
      {registration && <p className="hint">{t('Vähemalt 8 märki.')}</p>}
      {error && <p className="error" role="alert">{t(error)}</p>}
      {Object.values(errors).some(Boolean) && <span className="sr-only" role="alert">{t('Kontrolli vormi välju.')}</span>}
      <button className="submit" type="submit" disabled={busy}>
        {busy ? t('Palun oota...') : registration ? t('Loo konto') : t('Logi sisse')}
      </button>
    </form>
    <p className="form-footer">{registration ? t('Konto on juba olemas? ') : t('Sul ei ole veel kontot? ')}
      <Link to={registration ? '/login' : '/register'}>{registration ? t('Logi sisse') : t('Loo konto')}</Link>
    </p>
  </section>
}
