import { useI18n } from '../i18n/LanguageContext.js'

export default function LanguageSwitcher() {
  const { language, setLanguage, t } = useI18n()
  return <label className="language-switcher">
    <span className="sr-only">{t('Keel')}</span>
    <select value={language} onChange={event => setLanguage(event.target.value)}>
      <option value="et" lang="et">Eesti</option>
      <option value="ru" lang="ru">Русский</option>
      <option value="en" lang="en">English</option>
    </select>
  </label>
}
