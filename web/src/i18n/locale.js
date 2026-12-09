import messages from './messages.js'
import { monthLabel } from '../months.js'

export const languageKey = 'eelarve-language'
export const locales = { et: 'et-EE', ru: 'ru-RU', en: 'en-GB' }
export const isLanguage = value => Object.hasOwn(locales, value)

export function readLanguage() {
  try {
    const saved = localStorage.getItem(languageKey)
    return isLanguage(saved) ? saved : 'et'
  } catch { return 'et' }
}

export function createLocale(language) {
  const locale = locales[language]
  const money = new Intl.NumberFormat(locale, { style: 'currency', currency: 'EUR' })
  const date = new Intl.DateTimeFormat(locale, { day: '2-digit', month: '2-digit', year: 'numeric', timeZone: 'UTC' })
  const dateTime = new Intl.DateTimeFormat(locale, { dateStyle: 'medium', timeStyle: 'short' })
  const t = (key, values = {}) => {
    const translated = messages[key]?.[language] ?? key
    return translated.replace(/\{(\w+)\}/g, (placeholder, name) => Object.hasOwn(values, name) ? String(values[name]) : placeholder)
  }
  return {
    language, locale,
    t,
    apiMessage: message => t(Object.hasOwn(messages, message) ? message : 'Kontrolli sisestatud andmeid.'),
    formatMoney: value => money.format(value),
    formatDate: value => date.format(new Date(`${value}T12:00:00Z`)),
    formatDateTime: value => dateTime.format(new Date(value)),
    monthLabel: (value, short = false) => monthLabel(value, short, locale),
    axisMoney: value => new Intl.NumberFormat(locale, { notation: 'compact', maximumFractionDigits: 1 }).format(value),
  }
}
