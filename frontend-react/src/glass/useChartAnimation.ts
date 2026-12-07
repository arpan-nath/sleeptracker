// src/glass/useChartAnimation.ts — animation Chart.js d'un graphique (issue #100) : courte (400 ms) à l'arrivée de
// nouvelles données, aucune quand les mêmes données sont redessinées pour la langue ou le thème (pas de clignotement).
// Les données sont comparées par leur contenu : un écran qui les relit au changement de langue (Rapports) reçoit un
// nouvel objet, mais les mêmes nuits.
// Les données sont marquées « animées » à la fin de l'animation (onComplete), pas au premier dessin : en mode strict,
// l'effet est lancé deux fois et le premier graphique est détruit avant la fin de son animation.
// Jamais d'animation si l'utilisateur a demandé moins de mouvement.
import { useRef } from 'react'
import { prefersReducedMotion } from '../forms/formUtils'

/** Valeur de l'option `animation` de Chart.js. */
export type ChartAnimation = false | { duration: number; onComplete: () => void }

/**
 * Renvoie la fonction qui donne l'option `animation` à passer à chaque construction du graphique de `data`.
 * La fonction change à chaque rendu : l'appeler dans un effet au travers de useEffectEvent.
 */
export function useChartAnimation<T>(data: T): () => ChartAnimation {
  // Contenu des dernières données dont l'animation est allée jusqu'au bout
  const animated = useRef<string | null>(null)
  return () => {
    const signature = JSON.stringify(data)
    if (prefersReducedMotion() || animated.current === signature) return false
    return { duration: 400, onComplete: () => { animated.current = signature } }
  }
}
