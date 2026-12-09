import { useI18n } from '../i18n/LanguageContext.js'
import { useState } from 'react'
import { Link } from 'react-router-dom'
import useMutation from '../hooks/useMutation.js'
import { ErrorMessage } from '../components/Feedback.jsx'
import { parseAmount, today, validDate } from '../format.js'

export default function TransactionForm({ transaction, categories, onSaved, onCancel }) {
  const { t } = useI18n()
  const [values, setValues] = useState(() => transaction ? { ...transaction, amount: String(transaction.amount) } : {
    categoryId: '', amount: '', type: 'Expense', date: today(), description: '',
  })
  const [invalid, setInvalid] = useState('')
  const mutation = useMutation()
  function change(event) { setValues(current => ({ ...current, [event.target.name]: event.target.value })); setInvalid('') }
  async function save(event) {
    event.preventDefault()
    const amount = parseAmount(values.amount)
    if (amount === null) { setInvalid('Summa peab olema suurem kui 0 ja kuni kahe komakohaga.'); return }
    if (!categories.some(category => category.id === values.categoryId)) { setInvalid('Vali kategooria.'); return }
    if (!validDate(values.date)) { setInvalid('Sisesta korrektne kuupäev.'); return }
    if (!values.description.trim() || values.description.trim().length > 500) { setInvalid('Kirjeldus peab olema 1-500 märki.'); return }
    const result = await mutation.run(transaction ? `/transactions/${transaction.id}` : '/transactions', {
      method: transaction ? 'PUT' : 'POST', body: {
        amount, categoryId: values.categoryId, type: values.type, date: values.date, description: values.description.trim(),
      },
    })
    if (result.ok) onSaved()
  }
  return <section className="panel" aria-labelledby="transaction-form-title">
    <h2 id="transaction-form-title">{transaction ? t('Muuda tehingut') : t('Lisa tehing')}</h2>
    {categories.length === 0 && <p className="notice">{t('Lisa kõigepealt ')}<Link to="/categories">{t('kategooria')}</Link>.</p>}
    <form noValidate onSubmit={save}><fieldset disabled={mutation.busy || categories.length === 0}>
      <div className="form-grid">
        <div className="field"><label htmlFor="transaction-type">{t('Liik')}</label><select id="transaction-type" name="type" value={values.type} onChange={change}>
          <option value="Expense">{t('Kulu')}</option><option value="Income">{t('Tulu')}</option></select></div>
        <div className="field"><label htmlFor="transaction-amount">{t('Summa (EUR)')}</label><input id="transaction-amount" name="amount" inputMode="decimal" value={values.amount} onChange={change} /></div>
        <div className="field"><label htmlFor="transaction-date">{t('Kuupäev')}</label><input id="transaction-date" name="date" type="date" value={values.date} onChange={change} /></div>
        <div className="field"><label htmlFor="transaction-category">{t('Kategooria')}</label><select id="transaction-category" name="categoryId" value={values.categoryId} onChange={change}>
          <option value="">{t('Vali kategooria')}</option>{categories.map(category => <option key={category.id} value={category.id}>{category.name}</option>)}</select></div>
        <div className="field wide"><label htmlFor="transaction-description">{t('Kirjeldus')}</label><textarea id="transaction-description" name="description" value={values.description} maxLength={500} onChange={change} /></div>
      </div>
      {invalid && <p className="error" role="alert">{t(invalid)}</p>}<ErrorMessage error={mutation.error} />
      <div className="actions"><button type="submit">{mutation.busy ? t('Salvestan...') : t('Salvesta tehing')}</button>
        {transaction && <button className="secondary" type="button" onClick={onCancel}>{t('Loobu')}</button>}</div>
    </fieldset></form>
  </section>
}
