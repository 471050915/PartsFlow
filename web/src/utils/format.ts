import dayjs from 'dayjs'

export function fmtAmount(value?: number | null, empty = '—'): string {
  if (value === null || value === undefined) return empty
  return value.toLocaleString('zh-CN', {
    minimumFractionDigits: 2,
    maximumFractionDigits: 2,
  })
}

export function fmtDateTime(value?: string | null, empty = '—'): string {
  if (!value) return empty
  return dayjs(value).format('YYYY-MM-DD HH:mm')
}

export function fmtDate(value?: string | null, empty = '—'): string {
  if (!value) return empty
  return dayjs(value).format('YYYY-MM-DD')
}

export function todayStr(): string {
  return dayjs().format('YYYY-MM-DD')
}

export function daysAgoStr(days: number): string {
  return dayjs().subtract(days, 'day').format('YYYY-MM-DD')
}
