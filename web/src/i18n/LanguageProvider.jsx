import { useEffect, useMemo, useState } from 'react'
import { LanguageContext } from './LanguageContext.js'
import { createLocale, isLanguage, languageKey, readLanguage } from './locale.js'

export default function LanguageProvider({ children }) {
  const [language, updateLanguage] = useState(readLanguage)
  useEffect(() => {
    document.documentElement.lang = language
    try { localStorage.setItem(languageKey, language) } catch { /* The switch still works without storage. */ }
  }, [language])
  const value = useMemo(() => ({
    ...createLocale(language),
    setLanguage: next => { if (isLanguage(next)) updateLanguage(next) },
  }), [language])
  return <LanguageContext.Provider value={value}>{children}</LanguageContext.Provider>
}
