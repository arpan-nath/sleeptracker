// src/glass/sky.ts — moment de la journée du fond photo (essai « verre », option B), selon l'heure de l'appareil.
// Mêmes fondus que la page d'accueil (wwwroot/js/pages/home.js) : aube 6 h 00 → 6 h 55, nuit 23 h 10 → 0 h 30 ;
// en plus, l'après-midi 11 h 30 → 12 h 30 (l'accueil n'a pas de moment de jour).
import { useEffect, useState } from 'react'

export type Moment = 'night' | 'morning' | 'afternoon'

export const moments: readonly Moment[] = ['night', 'morning', 'afternoon']

// Minutes depuis minuit ; la nuit commence avant minuit et se termine après (24 h 30 = 0 h 30 le lendemain)
const fades: ReadonlyArray<{ to: Moment; start: number; end: number }> = [
  { to: 'morning', start: 6 * 60, end: 6 * 60 + 55 },
  { to: 'afternoon', start: 11 * 60 + 30, end: 12 * 60 + 30 },
  { to: 'night', start: 23 * 60 + 10, end: 24 * 60 + 30 },
]

export type Sky = {
  /** Photo d'arrivée, au-dessus */
  to: Moment
  /** Photo de départ, en dessous pendant le fondu */
  from: Moment
  /** Avancement du fondu : 0 = encore « from », 1 = entièrement « to » */
  progress: number
}

export function skyAt(minutes: number): Sky {
  // Avant 6 h, on est encore dans la nuit commencée la veille
  const t = minutes < fades[0].start ? minutes + 24 * 60 : minutes
  let i = fades.length - 1
  while (i > 0 && t < fades[i].start) i--
  const fade = fades[i]
  const from = fades[(i + fades.length - 1) % fades.length].to
  const progress = Math.max(0, Math.min(1, (t - fade.start) / (fade.end - fade.start)))
  return { to: fade.to, from, progress }
}

function minutesNow(): number {
  const now = new Date()
  return now.getHours() * 60 + now.getMinutes() + now.getSeconds() / 60
}

/** Moment courant, recalculé chaque minute et au retour sur l'onglet. */
export function useSky(): Sky {
  const [minutes, setMinutes] = useState(minutesNow)
  useEffect(() => {
    const update = () => setMinutes(minutesNow())
    const timer = window.setInterval(update, 60_000)
    const onVisible = () => { if (document.visibilityState === 'visible') update() }
    document.addEventListener('visibilitychange', onVisible)
    return () => {
      window.clearInterval(timer)
      document.removeEventListener('visibilitychange', onVisible)
    }
  }, [])
  return skyAt(minutes)
}
