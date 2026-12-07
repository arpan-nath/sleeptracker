import { useEffect, useRef, useState } from 'react'
import { animate } from 'animejs'
import { usePageStyles } from '../usePageStyles'
import css from './admin-notice.css?inline'

type Props = { text: string; tone?: 'success' | 'warning' | 'danger'; occurrence?: string | number; temporary?: boolean }

/** Confirmation locale : cinq secondes de lecture, puis fondu, sans déplacer les éléments voisins. */
export default function AdminNotice(props: Props) {
  usePageStyles(css)
  return <Notice key={`${props.occurrence ?? ''}:${props.text}:${props.temporary ?? true}`} {...props} />
}
function Notice({ text, tone = 'success', temporary = true }: Props) {
  const element = useRef<HTMLParagraphElement>(null)
  const [hidden, setHidden] = useState(false)
  useEffect(() => {
    if (!text || !temporary) return
    let animation: ReturnType<typeof animate> | undefined
    let fallback: number | undefined
    const timer = window.setTimeout(() => {
      if (!element.current || window.matchMedia('(prefers-reduced-motion: reduce)').matches) {
        setHidden(true)
        return
      }
      // La disparition reste fonctionnelle même si l’animation échoue ou est interrompue.
      fallback = window.setTimeout(() => setHidden(true), 300)
      try {
        animation = animate(element.current, { opacity: [1, 0], duration: 220, ease: 'out(2)', onComplete: () => setHidden(true) })
      } catch { setHidden(true) }
    }, 5000)
    return () => { window.clearTimeout(timer); window.clearTimeout(fallback); animation?.cancel() }
  }, [text, temporary])
  return <p ref={element} className={`st-admin-notice st-admin-notice--${tone}`} role="status" aria-live="polite"
            aria-atomic="true" style={{ visibility: hidden ? 'hidden' : undefined }}>{text}</p>
}
