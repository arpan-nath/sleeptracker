// src/screens/TicketScreen.tsx — conversation d'une demande : description, réponses, statut, réponse en bas.
// Une demande résolue reste lisible ; le champ de réponse est alors remplacé par une note.
import { router, Stack, useLocalSearchParams } from 'expo-router'
import { useCallback, useEffect, useRef, useState } from 'react'
import { Alert, FlatList, KeyboardAvoidingView, Platform, Pressable, StyleSheet, Text, TextInput, View } from 'react-native'
import { SafeAreaView } from 'react-native-safe-area-context'
import { ApiError } from '../api/apiFetch'
import { supportApi, type TicketMessage } from '../api/support'
import { useApi } from '../api/useApi'
import { useI18n } from '../i18n/i18n'
import { useLive } from '../realtime/SupportLiveProvider'
import { Button } from '../ui/Button'
import { errorMessage } from '../ui/errors'
import { Icon } from '../ui/Icon'
import { LoadError, Loading } from '../ui/Screen'
import { StatusBadge } from '../ui/StatusBadge'
import { fonts, radius, space, touch, useTheme } from '../ui/theme'
import { topicKey } from '../ui/topic'

export function TicketScreen() {
  const c = useTheme()
  const { t, formatDate, formatDateTime } = useI18n()
  const { id: rawId } = useLocalSearchParams<{ id: string }>()
  const id = Number(rawId)
  const { revision, refreshUnread } = useLive()
  const fetchTicket = useCallback(() => supportApi.get(id), [id])
  const { data: ticket, error: ticketError, reload: load } = useApi(fetchTicket, `${id}:${revision}`)
  const loadError = ticketError ? errorMessage(ticketError, t) : null
  const [reply, setReply] = useState('')
  const [sending, setSending] = useState(false)
  const [sendError, setSendError] = useState<string | null>(null)
  const list = useRef<FlatList<TicketMessage>>(null)

  // Lire la demande la marque comme lue : le compteur de non-lus suit
  useEffect(() => { if (ticket) refreshUnread() }, [ticket, refreshUnread])

  const send = async () => {
    setSending(true)
    setSendError(null)
    try {
      await supportApi.reply(id, reply)
      setReply('')
      load()
    } catch (e) {
      if (e instanceof ApiError && e.status === 409) load()
      setSendError(e instanceof ApiError && e.status === 422 ? (e.fieldErrors.body?.[0] ?? e.title ?? t('loadFailed')) : errorMessage(e, t, 'networkError'))
    } finally {
      setSending(false)
    }
  }

  const confirmResolve = () => {
    Alert.alert(t('resolveConfirmTitle'), t('resolveConfirmBody'), [
      { text: t('cancel'), style: 'cancel' },
      {
        text: t('resolve'),
        onPress: () => {
          supportApi.resolve(id).then(() => load()).catch((e) => setSendError(errorMessage(e, t, 'networkError')))
        },
      },
    ])
  }

  if (loadError && !ticket) return <LoadError message={loadError} onRetry={load} />
  if (!ticket) return <Loading />

  const header = (
    <View style={styles.head}>
      <Text style={[styles.subject, { color: c.text }]} accessibilityRole="header">{t(topicKey(ticket.topic))}</Text>
      <View style={styles.meta}>
        <StatusBadge status={ticket.status} />
        <Text style={[styles.metaText, { color: c.muted }]}>{t('openedOn', { date: formatDate(ticket.createdAt) })}</Text>
      </View>
      {ticket.report ? (
        <View style={styles.reportRef}>
          <Icon name="report" color={c.muted} />
          <Text style={[styles.metaText, { color: c.muted }]}>
            {t('reportRange', { start: formatDate(ticket.report.dateRangeStart), end: formatDate(ticket.report.dateRangeEnd) })}
          </Text>
        </View>
      ) : null}
      <View style={[styles.description, { backgroundColor: c.cardBg, borderColor: c.border }]}>
        <Text style={[styles.body, { color: c.text }]} selectable>{ticket.description}</Text>
      </View>
      {ticket.canReply ? (
        <Pressable
          onPress={confirmResolve}
          accessibilityRole="button"
          style={({ pressed }) => [styles.resolve, pressed && { backgroundColor: c.soft }]}
        >
          <Icon name="check" color={c.link} />
          <Text style={[styles.resolveText, { color: c.link }]}>{t('resolve')}</Text>
        </Pressable>
      ) : null}
    </View>
  )

  return (
    <SafeAreaView style={styles.page} edges={['left', 'right', 'bottom']}>
      <Stack.Screen options={{ title: t(topicKey(ticket.topic)) }} />
      <KeyboardAvoidingView style={styles.page} behavior={Platform.OS === 'ios' ? 'padding' : undefined} keyboardVerticalOffset={90}>
        <FlatList
          ref={list}
          data={ticket.messages}
          keyExtractor={(m) => String(m.id)}
          ListHeaderComponent={header}
          contentContainerStyle={styles.thread}
          onContentSizeChange={() => list.current?.scrollToEnd({ animated: false })}
          renderItem={({ item }) => {
            const mine = !item.fromSupport
            return (
              <View style={[styles.messageWrap, mine ? styles.mine : styles.theirs]}>
                <Text style={[styles.author, { color: c.muted }]}>
                  {mine ? t('you') : t('supportTeam')} · {formatDateTime(item.createdAt)}
                </Text>
                <View
                  style={[
                    styles.bubble,
                    mine
                      ? { backgroundColor: c.bubbleMine, borderBottomRightRadius: 4 }
                      : { backgroundColor: c.cardBg, borderColor: c.border, borderWidth: 1, borderBottomLeftRadius: 4 },
                  ]}
                >
                  <Text style={[styles.body, { color: mine ? c.onBubbleMine : c.text }]} selectable>{item.body}</Text>
                </View>
              </View>
            )
          }}
        />
        {ticket.canReply ? (
          <View style={[styles.composer, { borderTopColor: c.border, backgroundColor: c.pageBg }]}>
            {sendError ? <Text style={[styles.sendError, { color: c.danger }]} accessibilityRole="alert">{sendError}</Text> : null}
            <View style={styles.composerRow}>
              <TextInput
                value={reply}
                onChangeText={(v) => { setReply(v); setSendError(null) }}
                placeholder={t('replyPlaceholder')}
                accessibilityLabel={t('replyLabel')}
                placeholderTextColor={c.subtle}
                selectionColor={c.brand}
                cursorColor={c.brand}
                multiline
                maxLength={4000}
                style={[styles.input, { color: c.text, backgroundColor: c.cardBg, borderColor: c.controlBorder }]}
              />
              <Pressable
                onPress={() => void send()}
                disabled={sending || reply.trim().length === 0}
                accessibilityRole="button"
                accessibilityLabel={t('send')}
                accessibilityState={{ disabled: sending || reply.trim().length === 0, busy: sending }}
                style={({ pressed }) => [
                  styles.sendButton,
                  { backgroundColor: pressed ? c.actionPressed : c.action },
                  (sending || reply.trim().length === 0) && { opacity: 0.5 },
                ]}
              >
                <Icon name="send" color={c.onAction} />
              </Pressable>
            </View>
          </View>
        ) : (
          <View style={[styles.composer, { borderTopColor: c.border, backgroundColor: c.pageBg }]}>
            <Text style={[styles.resolvedNote, { color: c.muted }]}>
              {t('resolvedNotice', { date: ticket.resolvedAt ? formatDate(ticket.resolvedAt) : '' })}
            </Text>
            <Button label={t('newTicket')} variant="ghost" icon="plus" onPress={() => router.replace('/new')} />
          </View>
        )}
      </KeyboardAvoidingView>
    </SafeAreaView>
  )
}

const styles = StyleSheet.create({
  page: { flex: 1 },
  thread: { padding: space.lg, gap: space.lg },
  head: { gap: space.md, marginBottom: space.md },
  subject: { fontFamily: fonts.brand, fontSize: 26, lineHeight: 32, letterSpacing: -0.3 },
  meta: { flexDirection: 'row', alignItems: 'center', flexWrap: 'wrap', gap: space.sm },
  metaText: { fontFamily: fonts.regular, fontSize: 14, fontVariant: ['tabular-nums'] },
  reportRef: { flexDirection: 'row', alignItems: 'center', gap: space.sm },
  description: { borderWidth: 1, borderRadius: radius.card, padding: space.lg },
  body: { fontFamily: fonts.regular, fontSize: 16, lineHeight: 24 },
  resolve: { flexDirection: 'row', alignItems: 'center', gap: space.sm, alignSelf: 'flex-start', minHeight: touch, paddingHorizontal: space.sm, borderRadius: radius.control },
  resolveText: { fontFamily: fonts.semibold, fontSize: 15 },
  messageWrap: { gap: space.xs, maxWidth: '86%' },
  mine: { alignSelf: 'flex-end', alignItems: 'flex-end' },
  theirs: { alignSelf: 'flex-start', alignItems: 'flex-start' },
  author: { fontFamily: fonts.medium, fontSize: 12, fontVariant: ['tabular-nums'] },
  bubble: { borderRadius: 18, paddingHorizontal: space.lg, paddingVertical: space.md },
  composer: { borderTopWidth: StyleSheet.hairlineWidth, paddingHorizontal: space.lg, paddingVertical: space.md, gap: space.sm },
  composerRow: { flexDirection: 'row', alignItems: 'flex-end', gap: space.sm },
  input: { flex: 1, minHeight: touch, maxHeight: 140, borderWidth: 1, borderRadius: radius.control, paddingHorizontal: space.md, paddingTop: 11, paddingBottom: 11, fontFamily: fonts.regular, fontSize: 16 },
  sendButton: { width: touch, height: touch, borderRadius: radius.control, alignItems: 'center', justifyContent: 'center' },
  sendError: { fontFamily: fonts.medium, fontSize: 14 },
  resolvedNote: { fontFamily: fonts.regular, fontSize: 14, lineHeight: 20 },
})
