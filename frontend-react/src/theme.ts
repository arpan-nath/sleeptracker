// src/theme.ts — thème clair / sombre : data-bs-theme sur <html>, gardé dans localStorage « st-theme »
// (même mécanisme que l'app Razor ; le script d'index.html l'applique avant l'affichage).
export type Theme = 'light' | 'dark'

const STORAGE_KEY = 'st-theme'

export function currentTheme(): Theme {
  return document.documentElement.getAttribute('data-bs-theme') === 'dark' ? 'dark' : 'light'
}

export function setTheme(theme: Theme): void {
  document.documentElement.setAttribute('data-bs-theme', theme)
  try {
    localStorage.setItem(STORAGE_KEY, theme)
  } catch {
    /* choix gardé pour la page seulement */
  }
}
