// src/usePageStyles.ts — feuille de style propre à un écran, présente seulement tant que l'écran est affiché.
// Comme dans l'app Razor (@section Styles), chaque écran garde sa feuille : plusieurs définissent des classes communes
// comme .st-empty et .st-card__title, et ne doivent pas s'appliquer en même temps.
import { useInsertionEffect } from 'react'

export function usePageStyles(css: string): void {
  // Avant l'affichage : pas d'écran sans styles le temps d'une image
  useInsertionEffect(() => {
    const style = document.createElement('style')
    style.dataset.stPage = ''
    style.textContent = css
    document.head.appendChild(style)
    return () => style.remove()
  }, [css])
}
