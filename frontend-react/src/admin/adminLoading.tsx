// src/admin/adminLoading.tsx — indicateur de chargement différé (par défaut avec la classe admin).
import { DelayedLoading as SharedDelayedLoading } from '../shell/DelayedLoading'

export function DelayedLoading({
  active,
  className = 'st-admin__count',
  card = false,
  delayMs,
}: {
  active: boolean
  className?: string
  card?: boolean
  delayMs?: number
}) {
  return <SharedDelayedLoading active={active} className={className} card={card} delayMs={delayMs} />
}
