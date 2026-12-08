// src/glass/useScreenEntrance.ts — entrée d'un écran React (essai « verre », option B), comme dans la vidéo de référence :
// l'ancien écran disparaît d'un coup ; le titre passe d'un léger flou au net, les cartes apparaissent en plaques de verre
// puis leur contenu en fondu, une carte après l'autre ; les scores entiers défilent jusqu'à leur valeur.
// Issue #100 : seul le titre est flouté (flouter le contenu de chaque carte, par-dessus leur backdrop-filter, coûte cher
// et paraissait saccadé), et le décalage entre cartes est plafonné pour que l'entrée reste courte.
// anime.js v4, toujours optionnel : rien n'est caché en CSS ; en cas d'erreur, d'animation interrompue (changement
// d'écran) ou bloquée, tout est remis dans son état final, et jamais un faux chiffre ne reste affiché.
// Rien ne bouge avec « réduire les animations ». Seulement à l'arrivée sur un écran (pas au changement de période).
import { animate, utils, type AnimationParams } from 'animejs'
import { useLayoutEffect, type RefObject } from 'react'
import { prefersReducedMotion } from '../forms/formUtils'

const EASE = 'out(3)'
// Cartes des écrans (espace usager, administration et échec de chargement) ; un tableau replié reste hors animation
const CARDS = '.st-card, .st-admin__card, .st-admin__panel, .st-admin__quick, .st-admin__metric, .st-app-state--error'
// Scores entiers qui défilent : « 82 » dans « 82/100 », pas les durées ni les décimales
const COUNTERS = '.st-kpi__value, .st-ring__label strong, .st-last-score__value, .st-habit-score__value, .st-streak__value strong'
// Au-delà, l'entrée est forcément finie : on impose l'état final
const SAFETY_MS = 1400
// Décalage entre deux cartes, plafonné à la 6e : au-delà, les cartes arrivent ensemble
const STAGGER_MS = 35
const STAGGER_MAX = 5
// Fenêtre courte après le premier lot pour animer aussi les blocs chargés en parallèle (ex. stats admin)
const FOLLOWUP_MS = 450

type Finish = () => void

/** Retire les valeurs posées par l'animation : la feuille de style reprend la main. */
function clear(elements: Element[]) {
  for (const el of elements) {
    const { style } = el as HTMLElement
    style.removeProperty('opacity')
    style.removeProperty('filter')
    style.removeProperty('transform')
  }
}

/** Entrée douce (opacité, léger glissement vertical et flou optionnel) ; renvoie de quoi l'arrêter dans son état final. */
function reveal(elements: Element[], from: { opacity: number; blur?: number; y?: number }, duration: number, delay: number): Finish {
  const params: AnimationParams = { opacity: [from.opacity, 1], duration, delay, ease: EASE, onComplete: () => clear(elements) }
  utils.set(elements, { opacity: from.opacity })
  if (from.y !== undefined) {
    utils.set(elements, { translateY: from.y })
    params.translateY = [from.y, 0]
  }
  // Pas de filtre sur une carte : il gênerait son propre flou d'arrière-plan (backdrop-filter)
  if (from.blur !== undefined) {
    utils.set(elements, { filter: `blur(${from.blur}px)` })
    params.filter = [`blur(${from.blur}px)`, 'blur(0px)']
  }
  let animation: ReturnType<typeof animate>
  try {
    animation = animate(elements, params)
  } catch (error) {
    clear(elements) // rien ne reste transparent si anime.js échoue après la mise en place
    throw error
  }
  return () => {
    animation.cancel()
    clear(elements)
  }
}

function countUp(node: ChildNode, delay: number): Finish {
  const final = node.textContent ?? ''
  const counter = { value: 0 }
  // Si React réécrit le nombre pendant l'animation (score recalculé), on le laisse faire
  let written = '0'
  let done = false
  const write = (text: string) => {
    if (done || node.textContent !== written) return
    written = text
    node.textContent = text
  }
  node.textContent = written
  let animation: ReturnType<typeof animate> | undefined
  const finish = () => {
    animation?.cancel()
    write(final)
    done = true
  }
  try {
    animation = animate(counter, {
      value: Number(final), duration: 400, delay, ease: EASE,
      onUpdate: () => write(String(Math.round(counter.value))),
      onComplete: finish,
    })
  } catch (error) {
    finish()
    throw error
  }
  return finish
}

function revealCards(cards: HTMLElement[], finishers: Finish[]) {
  cards.forEach((card, i) => {
    const delay = Math.min(i, STAGGER_MAX) * STAGGER_MS
    const content = [...card.children]
    // La carte glisse et apparaît en douceur, puis son contenu suit sans flou
    finishers.push(reveal([card], { opacity: 0, y: 8 }, 280, delay))
    if (content.length) finishers.push(reveal(content, { opacity: 0 }, 240, delay + 70))
    for (const el of card.querySelectorAll<HTMLElement>(COUNTERS)) {
      const node = el.firstChild
      if (node?.nodeType === Node.TEXT_NODE && /^\d+$/.test(node.textContent ?? '')) finishers.push(countUp(node, delay + 90))
    }
  })
}

/** Anime l'entrée de l'écran affiché dans `main` à chaque changement de page (et au premier affichage). */
export function useScreenEntrance(main: RefObject<HTMLElement | null>, page: string, enabled = true): void {
  useLayoutEffect(() => {
    const root = main.current
    if (!enabled || !root || prefersReducedMotion()) return
    let titleDone = false
    let followupArmed = false
    const seen = new WeakSet<HTMLElement>()
    const finishers: Finish[] = []
    let safety = 0
    let followup = 0
    const finishAll = () => {
      for (const finish of finishers.splice(0)) finish()
    }
    const armSafety = () => {
      window.clearTimeout(safety)
      safety = window.setTimeout(finishAll, SAFETY_MS)
    }

    // Les cartes arrivent souvent après le titre (écran chargé à la demande, puis données de l'API) : on attend leur
    // apparition avant affichage (MutationObserver), puis on cesse d'observer après une courte fenêtre de suivi.
    const run = () => {
      try {
        // Dans l'espace admin, seule la colonne de contenu change : la barre latérale et le rapport IA restent stables
        const scope = root.querySelector<HTMLElement>('.st-admin__content') ?? root
        if (!titleDone) {
          const h1 = scope.querySelector<HTMLElement>('h1')
          if (h1) {
            titleDone = true
            finishers.push(reveal([h1.closest<HTMLElement>('header') ?? h1], { opacity: 0, blur: 4, y: 6 }, 300, 0))
            armSafety()
          }
        }
        const cards = [...scope.querySelectorAll<HTMLElement>(CARDS)].filter(
          (card) => !seen.has(card) && !card.closest('[hidden]') && !card.closest('.st-admin__aside') && !card.parentElement?.closest(CARDS),
        )
        if (cards.length) {
          for (const card of cards) seen.add(card)
          revealCards(cards, finishers)
          armSafety()
          if (!followupArmed) {
            followupArmed = true
            followup = window.setTimeout(() => observer.disconnect(), FOLLOWUP_MS)
          }
        }
      } catch (error) {
        // anime.js indisponible ou en erreur : le contenu s'affiche sans animation
        console.warn('Animation d\'entrée ignorée', error)
        finishAll()
        observer.disconnect()
      }
    }
    const observer = new MutationObserver(run)
    observer.observe(root, { childList: true, subtree: true })
    run()
    // Écran sans carte, ou données jamais reçues : on cesse d'attendre
    const stopWaiting = window.setTimeout(() => observer.disconnect(), 10_000)
    return () => {
      observer.disconnect()
      window.clearTimeout(stopWaiting)
      window.clearTimeout(followup)
      window.clearTimeout(safety)
      finishAll() // écran quitté en pleine animation : rien ne reste à moitié affiché
    }
  }, [main, page, enabled])
}
