// src/screens/TicketsScreen.tsx — « Mes demandes » : liste par dernière activité, statut écrit, réponses non lues.
import { router } from 'expo-router'
import { FlatList, Pressable, RefreshControl, StyleSheet, Text, View } from 'react-native'
import { SafeAreaView } from 'react-native-safe-area-context'
import { supportApi } from '../api/support'
import { useApi } from '../api/useApi'
import { useAuth } from '../auth/AuthProvider'
import { useI18n } from '../i18n/i18n'
import { useLive } from '../realtime/SupportLiveProvider'
import { Button } from '../ui/Button'
import { errorMessage } from '../ui/errors'
import { Icon } from '../ui/Icon'
import { LoadError, Loading } from '../ui/Screen'
import { StatusBadge } from '../ui/StatusBadge'
import { fonts, radius, space, touch, useTheme } from '../ui/theme'
import { topicKey } from '../ui/topic'

export function TicketsScreen() {
  const c = useTheme()
  const { t, formatDateTime } = useI18n()
  const { signOut } = useAuth()
  const { revision, unread } = useLive()
  const { data: tickets, error: loadError, reload } = useApi(supportApi.list, revision)
  const error = loadError ? errorMessage(loadError, t) : null

  return (
    <SafeAreaView style={[styles.page, { backgroundColor: c.pageBg }]} edges={['top', 'left', 'right', 'bottom']}>
      <View style={styles.header}>
        <View style={styles.headerText}>
          <Text style={[styles.title, { color: c.text }]} accessibilityRole="header">{t('ticketsTitle')}</Text>
          {unread > 0 ? (
            <Text style={[styles.unreadCount, { color: c.data }]} accessibilityLiveRegion="polite">
              {t(unread === 1 ? 'unreadOne' : 'unreadMany', { count: unread })}
            </Text>
          ) : null}
        </View>
        <Pressable
          onPress={() => void signOut()}
          accessibilityRole="button"
          accessibilityLabel={t('signOut')}
          hitSlop={8}
          style={({ pressed }) => [styles.iconButton, pressed && { backgroundColor: c.soft }]}
        >
          <Icon name="signOut" color={c.muted} />
        </Pressable>
      </View>

      {tickets === null && !error ? <Loading /> : null}
      {error && tickets === null ? <LoadError message={error} onRetry={reload} /> : null}

      {tickets !== null ? (
        <FlatList
          data={tickets}
          keyExtractor={(item) => String(item.id)}
          contentContainerStyle={tickets.length === 0 ? styles.emptyWrap : styles.list}
          refreshControl={<RefreshControl refreshing={false} onRefresh={reload} tintColor={c.brand} colors={[c.brand]} />}
          ItemSeparatorComponent={() => <View style={[styles.separator, { backgroundColor: c.border }]} />}
          ListHeaderComponent={error ? <Text style={[styles.inlineError, { color: c.danger }]} accessibilityRole="alert">{error}</Text> : undefined}
          ListEmptyComponent={
            <View style={styles.empty}>
              <Icon name="chat" color={c.brand} size={32} />
              <Text style={[styles.emptyTitle, { color: c.text }]}>{t('emptyTitle')}</Text>
              <Text style={[styles.emptyLead, { color: c.muted }]}>{t('emptyLead')}</Text>
            </View>
          }
          renderItem={({ item }) => (
            <Pressable
              onPress={() => router.push(`/ticket/${item.id}`)}
              accessibilityRole="button"
              accessibilityLabel={[t(topicKey(item.topic)), item.excerpt, item.unread ? t('unread') : null].filter(Boolean).join(', ')}
              style={({ pressed }) => [styles.row, { backgroundColor: pressed ? c.soft : c.cardBg }]}
            >
              <View style={styles.rowMain}>
                <View style={styles.rowTop}>
                  {item.unread ? <View style={[styles.unreadDot, { backgroundColor: c.data }]} /> : null}
                  <Text style={[styles.subject, { color: c.text, fontFamily: item.unread ? fonts.bold : fonts.semibold }]} numberOfLines={2}>
                    {t(topicKey(item.topic))}
                  </Text>
                </View>
                <Text style={[styles.excerpt, { color: c.muted }]} numberOfLines={2}>{item.excerpt}</Text>
                <View style={styles.rowMeta}>
                  <StatusBadge status={item.status} />
                  <Text style={[styles.date, { color: c.muted }]}>{formatDateTime(item.lastActivityAt)}</Text>
                </View>
                {item.unread ? <Text style={[styles.unreadLabel, { color: c.data }]}>{t('unread')}</Text> : null}
              </View>
              <Icon name="chevron" color={c.subtle} />
            </Pressable>
          )}
        />
      ) : null}

      <View style={[styles.footer, { borderTopColor: c.border }]}>
        <Button label={t('newTicket')} icon="plus" onPress={() => router.push('/new')} />
      </View>
    </SafeAreaView>
  )
}

const styles = StyleSheet.create({
  page: { flex: 1 },
  header: {
    flexDirection: 'row', alignItems: 'flex-start', justifyContent: 'space-between',
    paddingHorizontal: space.xl, paddingTop: space.lg, paddingBottom: space.md, gap: space.md,
  },
  headerText: { flex: 1, gap: space.xs },
  title: { fontFamily: fonts.brand, fontSize: 30, lineHeight: 36, letterSpacing: -0.4 },
  unreadCount: { fontFamily: fonts.medium, fontSize: 15, fontVariant: ['tabular-nums'] },
  iconButton: { width: touch, height: touch, borderRadius: radius.control, alignItems: 'center', justifyContent: 'center' },
  list: { marginHorizontal: space.lg, borderRadius: radius.card, overflow: 'hidden', marginBottom: space.lg },
  separator: { height: StyleSheet.hairlineWidth, marginLeft: space.lg },
  row: { flexDirection: 'row', alignItems: 'center', gap: space.md, paddingHorizontal: space.lg, paddingVertical: space.lg, minHeight: touch },
  rowMain: { flex: 1, gap: space.sm },
  rowTop: { flexDirection: 'row', alignItems: 'center', gap: space.sm },
  unreadDot: { width: 8, height: 8, borderRadius: 4 },
  subject: { flex: 1, fontSize: 16, lineHeight: 22 },
  excerpt: { fontFamily: fonts.regular, fontSize: 15, lineHeight: 21 },
  rowMeta: { flexDirection: 'row', alignItems: 'center', flexWrap: 'wrap', gap: space.sm },
  date: { fontFamily: fonts.regular, fontSize: 13, fontVariant: ['tabular-nums'] },
  unreadLabel: { fontFamily: fonts.semibold, fontSize: 13 },
  inlineError: { fontFamily: fonts.medium, fontSize: 14, padding: space.lg },
  emptyWrap: { flexGrow: 1, justifyContent: 'center' },
  empty: { alignItems: 'center', gap: space.md, paddingHorizontal: space.xxl, paddingBottom: space.xxl },
  emptyTitle: { fontFamily: fonts.semibold, fontSize: 18, textAlign: 'center' },
  emptyLead: { fontFamily: fonts.regular, fontSize: 15, lineHeight: 22, textAlign: 'center', maxWidth: 360 },
  footer: { paddingHorizontal: space.xl, paddingTop: space.md, paddingBottom: space.sm, borderTopWidth: StyleSheet.hairlineWidth },
})
