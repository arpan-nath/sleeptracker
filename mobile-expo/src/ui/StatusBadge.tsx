// src/ui/StatusBadge.tsx — statut d'une demande, toujours écrit en toutes lettres (jamais la couleur seule).
import { StyleSheet, Text, View } from 'react-native'
import type { TicketStatus } from '../api/support'
import { useI18n } from '../i18n/i18n'
import type { MessageKey } from '../i18n/messages'
import { fonts, radius, space, useTheme } from './theme'

const labels: Record<TicketStatus, MessageKey> = {
  open: 'statusOpen',
  'waiting-for-user': 'statusWaiting',
  resolved: 'statusResolved',
}

export function StatusBadge({ status }: { status: TicketStatus }) {
  const c = useTheme()
  const { t } = useI18n()
  const color = status === 'waiting-for-user' ? c.data : status === 'open' ? c.link : c.muted
  return (
    <View style={[styles.badge, { borderColor: color }]}>
      <View style={[styles.dot, { backgroundColor: color }]} />
      <Text style={[styles.text, { color }]}>{t(labels[status])}</Text>
    </View>
  )
}

const styles = StyleSheet.create({
  badge: {
    flexDirection: 'row', alignItems: 'center', gap: space.xs, alignSelf: 'flex-start',
    borderWidth: 1, borderRadius: radius.pill, paddingHorizontal: space.sm, paddingVertical: 2,
  },
  dot: { width: 6, height: 6, borderRadius: 3 },
  text: { fontFamily: fonts.medium, fontSize: 13 },
})
