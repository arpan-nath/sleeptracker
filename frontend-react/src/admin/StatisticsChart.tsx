// Diagramme repris de wwwroot/js/admin-statistics.js, avec destruction à chaque démontage React.
import { BarController, BarElement, CategoryScale, Chart, LinearScale, Tooltip } from 'chart.js'
import { useEffect, useRef } from 'react'
import { useI18n } from '../i18n/context'
Chart.register(BarController, BarElement, CategoryScale, LinearScale, Tooltip)
export default function StatisticsChart({ labels, values, name }: { labels: string[]; values: (number | null)[]; name: string }) {
  const canvas = useRef<HTMLCanvasElement>(null)
  const { t } = useI18n()
  useEffect(() => {
    if (!canvas.current) return
    const element = canvas.current
    let chart: Chart<'bar', (number | null)[], string> | undefined
    const draw = () => {
      chart?.destroy()
      const style = getComputedStyle(document.documentElement)
      const foreground = style.getPropertyValue('--bs-body-color').trim()
      chart = new Chart(element, {
        type: 'bar',
        data: { labels, datasets: [{ label: name, data: values, backgroundColor: style.getPropertyValue('--st-brand-strong').trim() }] },
        options: { responsive: true, maintainAspectRatio: false, animation: false,
          plugins: { legend: { display: false } },
          scales: { x: { ticks: { color: foreground, maxTicksLimit: 8 } }, y: { beginAtZero: true, ticks: { color: foreground, precision: 0 } } } },
      })
    }
    draw()
    const observer = new MutationObserver(draw)
    observer.observe(document.documentElement, { attributes: true, attributeFilter: ['data-bs-theme'] })
    return () => { observer.disconnect(); chart?.destroy() }
  }, [labels, values, name])
  return <div className="st-stats__chart mt-3"><canvas ref={canvas} role="img" aria-label={t('Activity chart. All values are available in the table below.')} /></div>
}
