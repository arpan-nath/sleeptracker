// src/shell/useScrollableNav.ts — pilule de navigation qui défile (téléphone, tablette, fenêtre étroite) : au doigt
// (natif), à la molette et en la tirant à la souris. Signale les liens cachés de chaque côté (data-st-more, fondu dans
// glass/glass.css). Un glissement à la souris n'ouvre pas le lien sur lequel il se termine ; un simple clic, si.
import { useEffect, type RefObject } from 'react'

/** Distance (px) au-delà de laquelle un appui de souris devient un glissement plutôt qu'un clic. */
const dragThreshold = 6

export function useScrollableNav(ref: RefObject<HTMLElement | null>, deps: readonly unknown[]): void {
  useEffect(() => {
    const nav = ref.current
    if (!nav) return

    // Liens cachés à gauche et/ou à droite : « start », « end », « start end » ou rien
    const mark = () => {
      const max = nav.scrollWidth - nav.clientWidth
      const more = [nav.scrollLeft > 1 && 'start', nav.scrollLeft < max - 1 && 'end'].filter(Boolean).join(' ')
      if (more) nav.setAttribute('data-st-more', more)
      else nav.removeAttribute('data-st-more')
    }

    // Molette verticale → défilement horizontal, tant que la pilule peut encore défiler dans ce sens ; au bout, la
    // page reprend la molette
    const onWheel = (event: WheelEvent) => {
      if (event.ctrlKey || Math.abs(event.deltaX) >= Math.abs(event.deltaY)) return
      const max = nav.scrollWidth - nav.clientWidth
      if (max <= 0) return
      const step = event.deltaMode === WheelEvent.DOM_DELTA_LINE ? event.deltaY * 16 : event.deltaY
      if ((step < 0 && nav.scrollLeft <= 0) || (step > 0 && nav.scrollLeft >= max - 1)) return
      event.preventDefault()
      nav.scrollLeft += step
    }

    // Glisser à la souris (le doigt et le stylet défilent nativement)
    let drag: { id: number; x: number; left: number; moved: boolean } | null = null
    let suppressClick = false
    const onPointerDown = (event: PointerEvent) => {
      if (event.pointerType !== 'mouse' || event.button !== 0 || nav.scrollWidth <= nav.clientWidth) return
      drag = { id: event.pointerId, x: event.clientX, left: nav.scrollLeft, moved: false }
    }
    const onPointerMove = (event: PointerEvent) => {
      if (!drag || event.pointerId !== drag.id) return
      const dx = event.clientX - drag.x
      if (!drag.moved && Math.abs(dx) < dragThreshold) return
      if (!drag.moved) {
        drag.moved = true
        nav.setPointerCapture(event.pointerId)
        nav.setAttribute('data-st-dragging', '')
      }
      nav.scrollLeft = drag.left - dx
    }
    const endDrag = () => {
      if (drag?.moved) suppressClick = true
      if (drag && nav.hasPointerCapture(drag.id)) nav.releasePointerCapture(drag.id)
      drag = null
      nav.removeAttribute('data-st-dragging')
      // Le clic qui suit le relâchement est annulé ; sans clic (relâché hors d'un lien), on n'attend pas le suivant
      window.setTimeout(() => { suppressClick = false }, 0)
    }
    const onClick = (event: MouseEvent) => {
      if (!suppressClick) return
      event.preventDefault()
      event.stopPropagation()
      suppressClick = false
    }
    // Un lien glissé à la souris ne doit pas lancer le glisser-déposer natif du navigateur
    const onDragStart = (event: DragEvent) => event.preventDefault()

    mark()
    const observer = new ResizeObserver(mark)
    observer.observe(nav)
    nav.addEventListener('scroll', mark, { passive: true })
    nav.addEventListener('wheel', onWheel, { passive: false })
    nav.addEventListener('pointerdown', onPointerDown)
    nav.addEventListener('pointermove', onPointerMove)
    nav.addEventListener('pointerup', endDrag)
    nav.addEventListener('pointercancel', endDrag)
    nav.addEventListener('lostpointercapture', endDrag)
    nav.addEventListener('click', onClick, true)
    nav.addEventListener('dragstart', onDragStart)
    window.addEventListener('blur', endDrag)
    return () => {
      observer.disconnect()
      nav.removeEventListener('scroll', mark)
      nav.removeEventListener('wheel', onWheel)
      nav.removeEventListener('pointerdown', onPointerDown)
      nav.removeEventListener('pointermove', onPointerMove)
      nav.removeEventListener('pointerup', endDrag)
      nav.removeEventListener('pointercancel', endDrag)
      nav.removeEventListener('lostpointercapture', endDrag)
      nav.removeEventListener('click', onClick, true)
      nav.removeEventListener('dragstart', onDragStart)
      window.removeEventListener('blur', endDrag)
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps -- recalcul quand les liens changent (écran, langue)
  }, deps)
}
