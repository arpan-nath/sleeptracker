// src/admin/adminLoading.tsx — évite le flash « Chargement… » sur les réponses rapides (< 250 ms).
import { useEffect, useState } from 'react'
import { useI18n } from '../i18n/context'

const DEFAULT_DELAY_MS = 250

/** Ne devient vrai qu'après `delayMs` continu : les requêtes locales rapides n'affichent jamais « Chargement… ». */
function useDelayedLoading(active: boolean, delayMs = DEFAULT_DELAY_MS): boolean {
  const [ready, setReady] = useState(false)
  const [previous, setPrevious] = useState(active)
  if (previous !== active) {
    setPrevious(active)
    if (!active && ready) setReady(false)
  }
  useEffect(() => {
    if (!active) return
    const timer = window.setTimeout(() => setReady(true), delayMs)
    return () => window.clearTimeout(timer)
  }, [active, delayMs])
  return active && ready
}

/** Indicateur de chargement discret, affiché seulement si l'attente dépasse le seuil (250 ms par défaut). */
export function DelayedLoading({
  active,
  className = 'st-admin__count',
  card = false,
  delayMs = DEFAULT_DELAY_MS,
}: {
  active: boolean
  className?: string
  card?: boolean
  delayMs?: number
}) {
  const { t } = useI18n()
  const visible = useDelayedLoading(active, delayMs)
  if (!visible) return null
  if (card) {
    return (
      <div className="st-admin__card st-admin__section mb-3 st-admin__loading" role="status">
        <p className="st-admin__count mb-0">{t('Loading…')}</p>
      </div>
    )
  }
  return <p className={className ? `${className} st-admin__loading` : 'st-admin__loading'} role="status">{t('Loading…')}</p>
}
