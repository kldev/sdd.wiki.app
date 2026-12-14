import { format, formatDistanceStrict, parseISO } from 'date-fns'
import { enGB } from 'date-fns/locale'

const numberFormat = new Intl.NumberFormat('en-GB')

export const num = (value: number) => numberFormat.format(value)

// Dates are text: day "2026-11-16", time "2026-11-16T08:12". parseISO reads them as local time, so a day never shifts.

/** "2026-11-16" → "Mon 16 Nov 2026" */
export const day = (iso: string) => format(parseISO(iso), 'EEE d MMM yyyy', { locale: enGB })

/** "2026-11-16" → "16 Nov" */
export const shortDay = (iso: string) => format(parseISO(iso), 'd MMM', { locale: enGB })

/** "2026-12-14T08:12" → "14 Dec, 08:12" */
export const dateTime = (iso: string) => format(parseISO(iso), 'd MMM, HH:mm', { locale: enGB })

/** Date → "2026-11-16" */
export const toIsoDate = (date: Date) => format(date, 'yyyy-MM-dd')

/** "2026-12-14T08:12" relative to now → "2 hours ago"; the API sends times with an offset ("…T08:12:00+00:00"). */
export const ago = (iso: string, now: string | Date) =>
  `${formatDistanceStrict(parseISO(iso), typeof now === 'string' ? parseISO(now) : now, { locale: enGB })} ago`

/** 15360 → "15 KB", 2.4e9 → "2.4 GB" */
export const bytes = (n: number) => {
  const units = ['B', 'KB', 'MB', 'GB', 'TB']
  let i = 0
  let v = n
  while (v >= 1024 && i < units.length - 1) {
    v /= 1024
    i++
  }
  return `${v >= 10 || i === 0 ? Math.round(v) : v.toFixed(1)} ${units[i]}`
}

/** "Ines Duarte" → "ID" */
export const initialsOf = (name: string) =>
  name
    .split(/\s+/)
    .filter(Boolean)
    .slice(0, 2)
    .map((w) => w[0]?.toUpperCase())
    .join('')
