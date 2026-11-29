// src/router.ts — navigation du client React entre ses écrans, sans rechargement (history.pushState).
// Écrans : tableau de bord (/app/) et suivi du sommeil (/app/tracking). Les autres pages restent dans l'app Razor.
import { useEffect, useState, type MouseEvent } from 'react'

const base = import.meta.env.BASE_URL // « /app/ »

export const appRoutes = {
  dashboard: base,
  tracking: `${base}tracking`,
  editNight: (id: number) => `${base}tracking?edit=${id}`,
} as const

export type Screen = 'dashboard' | 'tracking'

export function screenOf(pathname: string): Screen {
  return pathname.replace(/\/+$/, '') === appRoutes.tracking ? 'tracking' : 'dashboard'
}

/** Événement émis sur window par navigate() (history.pushState n'en émet aucun). */
export const navigationEvent = 'st-navigate'

/** Change d'écran (ou de paramètres) sans recharger la page. */
export function navigate(url: string, { replace = false } = {}): void {
  if (replace) window.history.replaceState(null, '', url)
  else window.history.pushState(null, '', url)
  window.dispatchEvent(new Event(navigationEvent))
}

/** Clic sur un lien interne : navigation sans rechargement, sauf ouverture dans un nouvel onglet (Ctrl, ⌘, Maj, clic du milieu). */
export function followLink(event: MouseEvent<HTMLAnchorElement>, url: string): void {
  if (event.defaultPrevented || event.metaKey || event.ctrlKey || event.shiftKey || event.altKey || event.button !== 0) return
  event.preventDefault()
  navigate(url)
}

/** Adresse courante (chemin + paramètres), mise à jour par navigate() et par les boutons précédent / suivant. */
export function useLocation(): { pathname: string; search: string } {
  const read = () => ({ pathname: window.location.pathname, search: window.location.search })
  const [location, setLocation] = useState(read)
  useEffect(() => {
    const update = () => setLocation(read())
    window.addEventListener('popstate', update)
    window.addEventListener(navigationEvent, update)
    return () => {
      window.removeEventListener('popstate', update)
      window.removeEventListener(navigationEvent, update)
    }
  }, [])
  return location
}
