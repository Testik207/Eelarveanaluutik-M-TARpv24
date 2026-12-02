const money = new Intl.NumberFormat('et-EE', { style: 'currency', currency: 'EUR' })
export const formatMoney = value => money.format(value)
export const today = () => {
  const date = new Date()
  return `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}-${String(date.getDate()).padStart(2, '0')}`
}
export function parseAmount(value, allowZero = false) {
  const text = value.trim().replace(',', '.')
  if (!/^\d+(\.\d{1,2})?$/.test(text)) return null
  const amount = Number(text)
  if (!Number.isSafeInteger(Math.round(amount * 100)) || amount < 0 || (!allowZero && amount === 0)) return null
  return amount
}
export function validDate(value) {
  if (!/^\d{4}-\d{2}-\d{2}$/.test(value) || value.startsWith('0000')) return false
  const date = new Date(value + 'T00:00:00Z')
  return !Number.isNaN(date.getTime()) && date.toISOString().slice(0, 10) === value
}
