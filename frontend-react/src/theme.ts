// src/theme.ts — thème clair / sombre : data-bs-theme sur <html>, gardé dans localStorage « st-theme »
// (même mécanisme que l'app Razor ; le script d'index.html l'applique avant l'affichage).
import { useEffect, useState } from 'react'
import { prefersReducedMotion } from './forms/formUtils'

export type Theme = 'light' | 'dark'

const STORAGE_KEY = 'st-theme'
const THEME_EVENT = 'st-theme-change'
let fadeTimer = 0

export function currentTheme(): Theme {
  return document.documentElement.getAttribute('data-bs-theme') === 'dark' ? 'dark' : 'light'
}

export function setTheme(theme: Theme): void {
  const root = document.documentElement
  const changed = currentTheme() !== theme
  if (changed && !prefersReducedMotion()) {
    root.classList.add('st-theme-fading')
    window.clearTimeout(fadeTimer)
    fadeTimer = window.setTimeout(() => root.classList.remove('st-theme-fading'), 320)
  }
  root.setAttribute('data-bs-theme', theme)
  try {
    localStorage.setItem(STORAGE_KEY, theme)
  } catch {
    /* choix gardé pour la page seulement */
  }
  window.dispatchEvent(new CustomEvent<Theme>(THEME_EVENT, { detail: theme }))
}

/** Suit le thème courant (`light` ou `dark`) sur `<html data-bs-theme>`. */
export function useTheme(): Theme {
  const [theme, setThemeState] = useState<Theme>(currentTheme)
  useEffect(() => {
    const sync = () => setThemeState(currentTheme())
    window.addEventListener(THEME_EVENT, sync)
    const observer = new MutationObserver(sync)
    observer.observe(document.documentElement, { attributes: true, attributeFilter: ['data-bs-theme'] })
    return () => {
      window.removeEventListener(THEME_EVENT, sync)
      observer.disconnect()
    }
  }, [])
  return theme
}
