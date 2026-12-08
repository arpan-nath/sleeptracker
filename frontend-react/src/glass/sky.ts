// src/glass/sky.ts — moment de la journée du fond photo (essai « verre », option B), selon l'heure de l'appareil.
// Aube 6 h 00 → 6 h 55, comme la page d'accueil (wwwroot/js/pages/home.js) ; après-midi 11 h 30 → 12 h 30 ; nuit
// 22 h 00 → 22 h 30, au début du crépuscule de l'accueil (22 h), pour que la soirée n'affiche plus la photo de jour.
import { useEffect, useState } from 'react'

export type Moment = 'night' | 'morning' | 'afternoon'

export const moments: readonly Moment[] = ['night', 'morning', 'afternoon']

// Minutes depuis minuit
const fades: ReadonlyArray<{ to: Moment; start: number; end: number }> = [
  { to: 'morning', start: 6 * 60, end: 6 * 60 + 55 },
  { to: 'afternoon', start: 11 * 60 + 30, end: 12 * 60 + 30 },
  { to: 'night', start: 22 * 60, end: 22 * 60 + 30 },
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

/** En mode clair, on évite la photo nocturne derrière le voile clair (rendu gris terne) : la nuit bascule sur le matin. */
export function skyForTheme(sky: Sky, theme: 'light' | 'dark'): Sky {
  if (theme !== 'light') return sky
  const remap = (moment: Moment): Moment => (moment === 'night' ? 'morning' : moment)
  const to = remap(sky.to)
  const from = remap(sky.from)
  return to === from ? { to, from, progress: 1 } : { to, from, progress: sky.progress }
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
