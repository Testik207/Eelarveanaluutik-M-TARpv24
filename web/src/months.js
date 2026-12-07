export const validMonth = value => /^(?!0000)\d{4}-(0[1-9]|1[0-2])$/.test(value)
export function previousMonth(value) {
  const date = new Date(`${value}-01T12:00:00Z`)
  date.setUTCMonth(date.getUTCMonth() - 1)
  return date.toISOString().slice(0, 7)
}
export function monthLabel(value, short = false) {
  return new Intl.DateTimeFormat('et-EE', { month: short ? 'short' : 'long', year: short ? '2-digit' : 'numeric', timeZone: 'UTC' })
    .format(new Date(`${value}-01T12:00:00Z`))
}
