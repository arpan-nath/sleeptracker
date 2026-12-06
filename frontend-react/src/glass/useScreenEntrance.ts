// src/glass/useScreenEntrance.ts — entrée d'un écran React (essai « verre », option B), comme dans la vidéo de référence :
// l'ancien écran disparaît d'un coup ; le titre passe du flou au net, les cartes apparaissent en plaques de verre puis
// leur contenu se précise, une carte après l'autre ; les scores entiers défilent jusqu'à leur valeur.
// anime.js v4, toujours optionnel : rien n'est caché en CSS ; en cas d'erreur, d'animation interrompue (changement
// d'écran) ou bloquée, tout est remis dans son état final, et jamais un faux chiffre ne reste affiché.
// Rien ne bouge avec « réduire les animations ». Seulement à l'arrivée sur un écran (pas au changement de période).
import { animate, utils, type AnimationParams } from 'animejs'
import { useLayoutEffect, type RefObject } from 'react'
import { prefersReducedMotion } from '../forms/formUtils'

const EASE = 'out(3)'
// Cartes des écrans (et échec de chargement d'un écran) ; un tableau de données replié reste hors de l'animation
const CARDS = '.st-card, .st-app-state--error'
// Scores entiers qui défilent : « 82 » dans « 82/100 », pas les durées ni les décimales
const COUNTERS = '.st-kpi__value, .st-ring__label strong, .st-last-score__value, .st-habit-score__value, .st-streak__value strong'
// Au-delà, l'entrée est forcément finie (la plus longue dure 40 × 10 + 140 + 400 ms) : on impose l'état final
const SAFETY_MS = 1500

type Finish = () => void

/** Retire les valeurs posées par l'animation : la feuille de style reprend la main. */
function clear(elements: Element[]) {
  for (const el of elements) {
    const { style } = el as HTMLElement
    style.removeProperty('opacity')
    style.removeProperty('filter')
  }
}

/** Fondu flou → net de quelques éléments ; renvoie de quoi l'arrêter net dans son état final. */
function reveal(elements: Element[], from: { opacity: number; blur?: number }, duration: number, delay: number): Finish {
  const params: AnimationParams = { opacity: [from.opacity, 1], duration, delay, ease: EASE, onComplete: () => clear(elements) }
  utils.set(elements, { opacity: from.opacity })
  // Pas de filtre sur une carte : il gênerait son propre flou d'arrière-plan (backdrop-filter)
  if (from.blur !== undefined) {
    utils.set(elements, { filter: `blur(${from.blur}px)` })
    params.filter = [`blur(${from.blur}px)`, 'blur(0px)']
  }
  const animation = animate(elements, params)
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
    const delay = Math.min(i, 10) * 40
    const content = [...card.children]
    // La plaque de verre d'abord, son contenu juste après
    finishers.push(reveal([card], { opacity: 0 }, 260, delay))
    if (content.length) finishers.push(reveal(content, { opacity: 0, blur: 8 }, 340, delay + 140))
    for (const el of card.querySelectorAll<HTMLElement>(COUNTERS)) {
      const node = el.firstChild
      if (node?.nodeType === Node.TEXT_NODE && /^\d+$/.test(node.textContent ?? '')) finishers.push(countUp(node, delay + 140))
    }
  })
}

/** Anime l'entrée de l'écran affiché dans `main` à chaque changement d'écran (et au premier affichage). */
export function useScreenEntrance(main: RefObject<HTMLElement | null>, screen: string, enabled = true): void {
  useLayoutEffect(() => {
    const root = main.current
    if (!enabled || !root || prefersReducedMotion()) return
    let titleDone = false
    let cardsDone = false
    const finishers: Finish[] = []
    let safety = 0
    const finishAll = () => {
      for (const finish of finishers.splice(0)) finish()
    }
    const armSafety = () => {
      window.clearTimeout(safety)
      safety = window.setTimeout(finishAll, SAFETY_MS)
    }

    // Les cartes arrivent souvent après le titre (écran chargé à la demande, puis données de l'API) : on attend leur
    // première apparition, avant que le navigateur ne les affiche (MutationObserver), puis on arrête d'observer.
    const run = () => {
      try {
        if (!titleDone) {
          const h1 = root.querySelector<HTMLElement>('h1')
          if (h1) {
            titleDone = true
            finishers.push(reveal([h1.closest<HTMLElement>('header') ?? h1], { opacity: 0, blur: 10 }, 380, 0))
            armSafety()
          }
        }
        if (!cardsDone) {
          const cards = [...root.querySelectorAll<HTMLElement>(CARDS)].filter((card) => !card.closest('[hidden]'))
          if (cards.length) {
            cardsDone = true
            revealCards(cards, finishers)
            armSafety()
          }
        }
      } catch (error) {
        // anime.js indisponible ou en erreur : le contenu s'affiche sans animation
        console.warn('Animation d\'entrée ignorée', error)
        finishAll()
        titleDone = cardsDone = true
      }
      if (titleDone && cardsDone) observer.disconnect()
    }
    const observer = new MutationObserver(run)
    observer.observe(root, { childList: true, subtree: true })
    run()
    // Écran sans carte, ou données jamais reçues : on cesse d'attendre
    const stopWaiting = window.setTimeout(() => observer.disconnect(), 10_000)
    return () => {
      observer.disconnect()
      window.clearTimeout(stopWaiting)
      window.clearTimeout(safety)
      finishAll() // écran quitté en pleine animation : rien ne reste à moitié affiché
    }
  }, [main, screen, enabled])
}
