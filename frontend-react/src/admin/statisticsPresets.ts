/** Bornes inclusives en UTC, identiques aux dates attendues par l’API des statistiques. */
export function statisticsPresets(now = new Date()) {
  const today = new Date(Date.UTC(now.getUTCFullYear(), now.getUTCMonth(), now.getUTCDate()))
  const iso = (date: Date) => date.toISOString().slice(0, 10)
  const ago = (days: number) => {
    const date = new Date(today)
    date.setUTCDate(date.getUTCDate() - days)
    return iso(date)
  }
  const to = iso(today)
  return [
    { label: 'Today', from: to, to },
    { label: 'Last 7 days', from: ago(6), to },
    { label: 'Last 30 days', from: ago(29), to },
    { label: 'This year', from: `${today.getUTCFullYear()}-01-01`, to },
  ] as const
}
