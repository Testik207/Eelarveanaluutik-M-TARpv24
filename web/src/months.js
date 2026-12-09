export const validMonth = value => /^(?!0000)\d{4}-(0[1-9]|1[0-2])$/.test(value)
export function previousMonth(value) {
  const date = new Date(`${value}-01T12:00:00Z`)
  date.setUTCMonth(date.getUTCMonth() - 1)
  return date.toISOString().slice(0, 7)
}
export function monthLabel(value, short = false, locale = 'et-EE') {
  return new Intl.DateTimeFormat(locale, { month: short ? 'short' : 'long', year: short ? '2-digit' : 'numeric', timeZone: 'UTC' })
    .format(new Date(`${value}-01T12:00:00Z`))
}

export function monthRange(month) {
  const [year, value] = month.split('-').map(Number)
  const leap = year % 4 === 0 && (year % 100 !== 0 || year % 400 === 0)
  const days = [31, leap ? 29 : 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31][value - 1]
  return { from: `${month}-01`, to: `${month}-${days}` }
}
