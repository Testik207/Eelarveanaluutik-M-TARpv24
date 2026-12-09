import { readdirSync, readFileSync } from 'node:fs'
import { join, resolve } from 'node:path'
import { expect, it } from 'vitest'
import messages from './messages.js'
import { createLocale, locales } from './locale.js'

it('provides Russian and English text with the same placeholders for every message', () => {
  const placeholders = value => [...value.matchAll(/\{(\w+)\}/g)].map(match => match[1]).sort()
  for (const [source, translations] of Object.entries(messages)) {
    for (const language of Object.keys(locales)) {
      const value = language === 'et' ? translations.et ?? source : translations[language]
      expect(value, `${language}: ${source}`).toBeTruthy()
      expect(placeholders(value), `${language}: ${source}`).toEqual(placeholders(source))
    }
  }
})

it('includes every literal translation key used by the interface', () => {
  const sourceRoot = resolve('src')
  function check(directory) {
    for (const entry of readdirSync(directory, { withFileTypes: true })) {
      const path = join(directory, entry.name)
      if (entry.isDirectory()) check(path)
      else if (entry.name.endsWith('.jsx') && !entry.name.includes('.test.')) {
        for (const match of readFileSync(path, 'utf8').matchAll(/\bt\('((?:\\.|[^'\\])*)'/g)) {
          const key = match[1].replace(/\\'/g, "'")
          expect(Object.hasOwn(messages, key), `${entry.name}: ${key}`).toBe(true)
        }
      }
    }
  }
  check(sourceRoot)
})

it('formats dates, months and euro amounts for each locale without changing values', () => {
  for (const language of Object.keys(locales)) {
    const active = createLocale(language)
    expect(active.formatMoney(1234.56)).toBe(new Intl.NumberFormat(locales[language], { style: 'currency', currency: 'EUR' }).format(1234.56))
    expect(active.formatMoney(0)).toContain('0')
    expect(active.monthLabel('2024-02')).toBe(new Intl.DateTimeFormat(locales[language], { month: 'long', year: 'numeric', timeZone: 'UTC' }).format(new Date('2024-02-01T12:00:00Z')))
  }
  expect(createLocale('et').formatDate('2024-02-29')).toBe('29.02.2024')
  expect(createLocale('ru').formatDate('2024-02-29')).toBe('29.02.2024')
  expect(createLocale('en').formatDate('2024-02-29')).toBe('29/02/2024')
})

it('inserts user text once without interpreting its contents or exposing unknown server errors', () => {
  const { t, apiMessage } = createLocale('ru')
  expect(t('Tere, {name}!', { name: 'Toit {name}' })).toBe('Привет, Toit {name}!')
  expect(apiMessage('An unexpected internal database detail')).toBe('Проверь введённые данные.')
})
