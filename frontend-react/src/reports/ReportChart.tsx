import { CategoryScale, Chart, LineController, LineElement, LinearScale, PointElement, Tooltip } from 'chart.js'
import { useEffect, useEffectEvent, useRef } from 'react'
import type { ReportNight } from '../api/reports'
import { useChartAnimation } from '../glass/useChartAnimation'
import { useI18n } from '../i18n/context'

Chart.register(LineController, LineElement, PointElement, CategoryScale, LinearScale, Tooltip)

export default function ReportChart({ nights }: { nights: ReportNight[] }) {
  const canvasRef = useRef<HTMLCanvasElement>(null)
  const { t, lang, dayShort, dayLong } = useI18n()
  // Animation : seulement à l'arrivée de nouvelles nuits, pas au redessin (langue, thème)
  const chartAnimation = useEffectEvent(useChartAnimation(nights))

  useEffect(() => {
    const canvas = canvasRef.current
    if (!canvas) return
    let chart: Chart<'line', Array<number | null>, string> | undefined
    const draw = () => {
      chart?.destroy()
      const page = canvas.closest('.st-reports') ?? document.documentElement
      const value = (name: string) => getComputedStyle(page).getPropertyValue(name).trim()
      const surface = getComputedStyle(canvas.closest('.st-card') ?? page).backgroundColor
      const ink = getComputedStyle(document.body).color
      const color = value('--st-data')
      const grid = value('--st-chart-grid')
      const muted = value('--st-muted')
      Chart.defaults.font.family = getComputedStyle(document.body).fontFamily
      chart = new Chart(canvas, {
        type: 'line',
        data: {
          labels: nights.map((night) => dayShort(night.date)),
          datasets: [{
            data: nights.map((night) => night.score),
            spanGaps: true,
            borderColor: color,
            borderWidth: 2,
            tension: 0.3,
            pointRadius: 4,
            pointHoverRadius: 6,
            pointBackgroundColor: color,
            pointBorderColor: surface,
            pointBorderWidth: 2,
          }],
        },
        options: {
          maintainAspectRatio: false,
          animation: chartAnimation(),
          interaction: { mode: 'index', intersect: false },
          plugins: {
            legend: { display: false },
            tooltip: {
              backgroundColor: surface,
              titleColor: ink,
              bodyColor: ink,
              borderColor: grid,
              borderWidth: 1,
              padding: 10,
              cornerRadius: 8,
              displayColors: false,
              callbacks: {
                title: (items) => {
                  const label = dayLong(nights[items[0].dataIndex].date)
                  return label.charAt(0).toLocaleUpperCase(lang) + label.slice(1)
                },
                label: (item) => t('Score: {0}/100', typeof item.raw === 'number' ? item.raw : '—'),
              },
            },
          },
          scales: {
            x: { grid: { display: false }, border: { display: false }, ticks: { color: muted, maxRotation: 0, autoSkip: true } },
            y: { min: 0, max: 100, grid: { color: grid }, border: { display: false }, ticks: { color: muted, stepSize: 20 } },
          },
        },
      })
    }
    draw()
    const themeObserver = new MutationObserver(draw)
    themeObserver.observe(document.documentElement, { attributes: true, attributeFilter: ['data-bs-theme'] })
    return () => {
      themeObserver.disconnect()
      chart?.destroy()
    }
  }, [nights, dayShort, dayLong, lang, t])

  return <canvas ref={canvasRef} role="img" aria-label={t('Sleep Score per night, out of 100.')} />
}
