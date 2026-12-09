import { createContext, useContext } from 'react'
import { createLocale } from './locale.js'

export const LanguageContext = createContext({ ...createLocale('et'), setLanguage: () => {} })
export const useI18n = () => useContext(LanguageContext)
