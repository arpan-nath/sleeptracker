// src/dashboard/charts.ts — graphiques Chart.js du tableau de bord : même rendu que wwwroot/js/pages/dashboard.js
// (durée par nuit avec l'objectif, évolution du score, heures de coucher et de lever avec moyenne ± écart-type).
// Aucun calcul de score ni de moyenne : les valeurs viennent du serveur. Couleurs lues dans les tokens (--st-data…).
import {
  BarController,
  BarElement,
  CategoryScale,
  Chart,
  LinearScale,
  LineController,
  LineElement,
  PointElement,
  Tooltip,
  type ChartDataset,
  type ChartOptions,
  type ChartType,
  type Plugin,
  type TooltipItem,
} from 'chart.js'
import type { Dashboard } from '../api/dashboard'
import type { I18n } from '../i18n/context'
import { asDate } from '../i18n/format'
import type { ChartAnimation } from '../glass/useChartAnimation'

Chart.register(BarController, BarElement, LineController, LineElement, PointElement, CategoryScale, LinearScale, Tooltip)

export interface ChartCanvases {
  duration: HTMLCanvasElement | null
  score: HTMLCanvasElement | null
  routine: HTMLCanvasElement | null
}

interface GuideOptions {
  /** Ligne pointillée (ex. objectif de durée), en valeur de l'axe y. */
  line?: number
  /** Zones [de, à] sur l'axe y (moyenne ± écart-type). */
  bands?: Array<[number, number]>
  color: string
}

// Options du greffon « stGuides » reconnues par le typage de Chart.js
declare module 'chart.js' {
  // eslint-disable-next-line @typescript-eslint/no-unused-vars
  interface PluginOptionsByType<TType extends ChartType> {
    stGuides?: GuideOptions
  }
}

// Objectif (ligne pointillée) et zones moyenne ± écart-type, dessinés sous les barres
const guides: Plugin = {
  id: 'stGuides',
  beforeDatasetsDraw(chart, _args, opts: GuideOptions) {
    const { ctx, chartArea: area, scales } = chart
    const y = scales.y
    if (!y || !opts?.color) return
    ctx.save()
    for (const [from, to] of opts.bands ?? []) {
      const top = y.getPixelForValue(from)
      const bottom = y.getPixelForValue(to)
      ctx.globalAlpha = 0.18
      ctx.fillStyle = opts.color
      ctx.fillRect(area.left, Math.min(top, bottom), area.width, Math.abs(bottom - top))
    }
    if (opts.line !== undefined) {
      const py = Math.round(y.getPixelForValue(opts.line)) + 0.5
      ctx.globalAlpha = 1
      ctx.strokeStyle = opts.color
      ctx.lineWidth = 1.5
      ctx.setLineDash([5, 4])
      ctx.beginPath()
      ctx.moveTo(area.left, py)
      ctx.lineTo(area.right, py)
      ctx.stroke()
    }
    ctx.restore()
  },
}

function palette(card: Element | null) {
  const css = getComputedStyle(document.documentElement)
  const v = (name: string) => css.getPropertyValue(name).trim()
  return {
    data: v('--st-data'),
    habits: v('--bs-link-color'),
    grid: v('--st-chart-grid'),
    text: v('--st-muted'),
    ink: getComputedStyle(document.body).color,
    surface: card ? getComputedStyle(card).backgroundColor : v('--st-card-bg'),
  }
}

/** Construit les trois graphiques ; renvoie la fonction qui les détruit. `animation` vient de useChartAnimation. */
export function buildCharts(canvases: ChartCanvases, data: Dashboard, i18n: I18n, showHabitScore: boolean, animation: ChartAnimation): () => void {
  const nights = data.nights
  if (nights.length === 0) return () => {}

  const c = palette(canvases.duration?.closest('.st-card') ?? null)
  const { t } = i18n
  const minutesPerDay = 24 * 60

  const clock = (minutes: number) => {
    const m = (((Math.round(minutes) + data.dayStartHour * 60) % minutesPerDay) + minutesPerDay) % minutesPerDay
    return `${String(Math.floor(m / 60)).padStart(2, '0')}:${String(m % 60).padStart(2, '0')}`
  }
  const hoursText = (minutes: number) => {
    const total = Math.round(minutes)
    const h = Math.floor(total / 60)
    const m = total % 60
    return m ? t('{0} h {1:00}', h, m) : t('{0} h', h)
  }
  const dayShort = new Intl.DateTimeFormat(i18n.lang, { weekday: 'short', day: 'numeric' })
  const dayMonth = new Intl.DateTimeFormat(i18n.lang, { day: 'numeric', month: 'short' })
  const labels = nights.map((n) => (nights.length <= 7 ? dayShort : dayMonth).format(asDate(n.date)))
  const titleFor = (items: TooltipItem<'bar' | 'line'>[]) => {
    const s = i18n.dayLong(nights[items[0].dataIndex].date)
    return s.charAt(0).toUpperCase() + s.slice(1)
  }

  Chart.defaults.font.family = getComputedStyle(document.body).fontFamily
  Chart.defaults.font.size = 12

  function baseOptions<T extends 'bar' | 'line'>(): ChartOptions<T> {
    return {
      maintainAspectRatio: false,
      animation,
      interaction: { mode: 'index', intersect: false },
      plugins: {
        legend: { display: false },
        tooltip: {
          backgroundColor: c.surface,
          titleColor: c.ink,
          bodyColor: c.ink,
          borderColor: c.grid,
          borderWidth: 1,
          padding: 10,
          cornerRadius: 8,
          displayColors: false,
          titleFont: { weight: 700 },
          callbacks: { title: titleFor },
        },
      },
      scales: {
        x: {
          grid: { display: false },
          border: { display: false },
          ticks: { color: c.text, maxRotation: 0, autoSkip: true, maxTicksLimit: 8 },
        },
        y: { grid: { color: c.grid }, border: { display: false }, ticks: { color: c.text } },
      },
    } as unknown as ChartOptions<T>
  }

  const thin = nights.length > 30
  const charts: Chart[] = []

  if (canvases.duration) {
    const o = baseOptions<'bar'>()
    Object.assign(o.scales!.y!, { min: 0, suggestedMax: Math.max(600, data.targetSleepMinutes + 60) })
    Object.assign(o.scales!.y!.ticks!, { stepSize: 120, callback: (v: number | string) => t('{0} h', Number(v) / 60) })
    o.plugins!.stGuides = { line: data.targetSleepMinutes, color: c.text }
    o.plugins!.tooltip!.callbacks!.label = (i) => t('{0} of sleep', hoursText(Number(i.raw)))
    charts.push(
      new Chart(canvases.duration, {
        type: 'bar',
        data: {
          labels,
          datasets: [
            {
              data: nights.map((n) => Math.max(0, n.actualSleepMinutes)),
              backgroundColor: c.data,
              hoverBackgroundColor: c.data,
              borderRadius: { topLeft: 4, topRight: 4 },
              borderSkipped: 'start',
              maxBarThickness: 36,
              barPercentage: thin ? 0.9 : 0.7,
              categoryPercentage: thin ? 0.95 : 0.8,
            },
          ],
        },
        options: o,
        plugins: [guides],
      }),
    )
  }

  if (canvases.score) {
    // Le repli sert quand le client est chargé avant la nouvelle version de l'API.
    const points = data.scoreTrend ?? nights.map(n => ({ date: n.date, sleepScore: n.totalScore, habitDate: n.date, habitScore: null }))
    const o = baseOptions<'line'>()
    Object.assign(o.scales!.y!, { min: 0, max: 100 })
    Object.assign(o.scales!.y!.ticks!, { stepSize: 25 })
    o.plugins!.tooltip!.callbacks!.title = (items) => t('Night ending on {0}', i18n.dayLong(points[items[0].dataIndex].date))
    o.plugins!.tooltip!.callbacks!.label = (i) => i.datasetIndex === 0
      ? t('Sleep Score: {0}/100', Number(i.raw))
      : t('{0} · Habit Score: {1}/100', i18n.dayLong(points[i.dataIndex].habitDate), Number(i.raw))
    const line = {
      spanGaps: false, borderWidth: 2, tension: 0.25,
      pointRadius: points.length > 30 ? 2 : 4, pointHoverRadius: 6,
      pointBorderColor: c.surface, pointBorderWidth: 1,
    }
    const datasets: ChartDataset<'line', Array<number | null>>[] = [{
      ...line, data: points.map(n => n.sleepScore),
      borderColor: c.data, pointBackgroundColor: c.data,
    }]
    if (points.some(n => n.habitScore !== null)) {
      datasets.push({
        ...line, data: points.map(n => n.habitScore), hidden: !showHabitScore,
        borderColor: c.habits, pointBackgroundColor: c.habits, borderDash: [5, 4],
        pointStyle: 'rectRot',
      })
    }
    charts.push(
      new Chart(canvases.score, {
        type: 'line',
        data: { labels: points.map(n => (points.length <= 7 ? dayShort : dayMonth).format(asDate(n.date))), datasets },
        options: o,
      }),
    )
  }

  const s = data.summary
  if (canvases.routine && s.bedtimeMeanMinutes !== null && s.wakeTimeMeanMinutes !== null) {
    const beds = nights.map((n) => n.bedtimeMinutes)
    const wakes = nights.map((n) => n.wakeTimeMinutes)
    const bedSd = s.bedtimeStdDevMinutes ?? 0
    const wakeSd = s.wakeTimeStdDevMinutes ?? 0
    const bands: Array<[number, number]> = [
      [s.bedtimeMeanMinutes - bedSd, s.bedtimeMeanMinutes + bedSd],
      [s.wakeTimeMeanMinutes - wakeSd, s.wakeTimeMeanMinutes + wakeSd],
    ]
    // Bornes sur toutes les heures et les deux zones : un coucher avant 18 h ou un lever après 18 h reste visible
    const all = [...beds, ...wakes, ...bands.flat()]
    const lo = Math.floor((Math.min(...all) - 30) / 120) * 120
    const hi = Math.ceil((Math.max(...all) + 30) / 120) * 120
    const o = baseOptions<'bar'>()
    Object.assign(o.scales!.y!, { reverse: true, min: lo, max: hi })
    Object.assign(o.scales!.y!.ticks!, { stepSize: 120, callback: (v: number | string) => clock(Number(v)) })
    o.plugins!.stGuides = { bands, color: c.data }
    o.plugins!.tooltip!.callbacks!.label = (i) => {
      const [bed, wake] = i.raw as [number, number]
      return t('Bedtime {0} · Wake-up {1}', clock(bed), clock(wake))
    }
    charts.push(
      new Chart(canvases.routine, {
        type: 'bar',
        data: {
          labels,
          datasets: [
            {
              data: nights.map((n) => [n.bedtimeMinutes, n.wakeTimeMinutes] as [number, number]),
              backgroundColor: c.data,
              hoverBackgroundColor: c.data,
              borderRadius: 4,
              borderSkipped: false,
              maxBarThickness: 22,
              barPercentage: thin ? 0.9 : 0.5,
              categoryPercentage: thin ? 0.95 : 0.8,
            },
          ],
        },
        options: o,
        plugins: [guides],
      }),
    )
  }

  return () => charts.forEach((chart) => chart.destroy())
}

/** Affiche ou masque le score d'habitudes sans reconstruire les autres graphiques. */
export function setHabitSeriesVisible(canvas: HTMLCanvasElement | null, visible: boolean): void {
  const chart = canvas ? Chart.getChart(canvas) : undefined
  if (!chart || chart.data.datasets.length < 2) return
  chart.setDatasetVisibility(1, visible)
  chart.update('none')
}
