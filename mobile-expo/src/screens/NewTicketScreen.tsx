// src/screens/NewTicketScreen.tsx — nouvelle demande : sujet à choisir (Rapports, Crédits, Compte, Autre), description et
// rapport terminé facultatif.
// Rapports proposés par l'API (/api/support/reports) ; erreurs par champ traduites par le serveur.
import { router } from 'expo-router'
import { useState, type ReactNode } from 'react'
import { KeyboardAvoidingView, Platform, Pressable, ScrollView, StyleSheet, Text, View } from 'react-native'
import { SafeAreaView } from 'react-native-safe-area-context'
import { ApiError } from '../api/apiFetch'
import { supportApi, type ReportRef, type TicketTopic } from '../api/support'
import { useApi } from '../api/useApi'
import { useI18n } from '../i18n/i18n'
import { useLive } from '../realtime/SupportLiveProvider'
import { Button } from '../ui/Button'
import { errorMessage } from '../ui/errors'
import { Field } from '../ui/Field'
import { Icon } from '../ui/Icon'
import { LoadError, Loading } from '../ui/Screen'
import { fonts, radius, space, touch, useTheme } from '../ui/theme'
import { topicKey } from '../ui/topic'

export function NewTicketScreen() {
  const c = useTheme()
  const { t, formatDate } = useI18n()
  const { refreshUnread } = useLive()
  const { data: options, error: optionsError, reload: reloadOptions } = useApi(supportApi.options, 'options')
  const [topic, setTopic] = useState<TicketTopic | null>(null)
  const [description, setDescription] = useState('')
  const [reportId, setReportId] = useState<number | null>(null)
  const [sending, setSending] = useState(false)
  const [errors, setErrors] = useState<Record<string, string>>({})
  const [formError, setFormError] = useState<string | null>(null)


  const send = async () => {
    setSending(true)
    setFormError(null)
    try {
      const { id } = await supportApi.create({ topic, description, reportId })
      refreshUnread()
      router.replace(`/ticket/${id}`)
    } catch (e) {
      if (e instanceof ApiError && e.status === 422) {
        setErrors(Object.fromEntries(Object.entries(e.fieldErrors).map(([k, v]) => [k, v[0] ?? ''])))
        setFormError(e.title ?? null)
      } else {
        setFormError(errorMessage(e, t, 'networkError'))
      }
      setSending(false)
    }
  }

  if (optionsError && !options) return <LoadError message={errorMessage(optionsError, t)} onRetry={reloadOptions} />
  if (!options) return <Loading />

  const range = (r: ReportRef) => t('reportRange', { start: formatDate(r.dateRangeStart), end: formatDate(r.dateRangeEnd) })

  return (
    <SafeAreaView style={styles.page} edges={['left', 'right', 'bottom']}>
      <KeyboardAvoidingView style={styles.page} behavior={Platform.OS === 'ios' ? 'padding' : undefined}>
        <ScrollView contentContainerStyle={styles.form} keyboardShouldPersistTaps="handled">
          {formError ? <Text style={[styles.formError, { color: c.danger }]} accessibilityRole="alert">{formError}</Text> : null}
          <ChoiceGroup
            label={t('subject')}
            error={errors.topic}
            selected={topic}
            onSelect={(v) => { setTopic(v); setErrors(({ topic: _, ...rest }) => rest) }}
            options={options.topics.map((v) => ({ value: v, label: t(topicKey(v)) }))}
          />
          <Field
            label={t('description')}
            hint={t('descriptionHint')}
            value={description}
            onChangeText={(v) => { setDescription(v); setErrors(({ description: _, ...rest }) => rest) }}
            maxLength={options.maxBodyLength}
            error={errors.description}
            multiline
            autoCapitalize="sentences"
          />
          {options.reports.length > 0 ? (
            <ChoiceGroup
              label={t('report')}
              error={errors.reportId}
              selected={reportId}
              onSelect={(v) => { setReportId(v); setErrors(({ reportId: _, ...rest }) => rest) }}
              options={[
                { value: null, label: t('noReport') },
                ...options.reports.map((r) => ({ value: r.id, label: range(r), icon: <Icon name="report" color={c.muted} /> })),
              ]}
            />
          ) : null}
          <Text style={[styles.note, { color: c.subtle }]}>{t('medicalNote')}</Text>
        </ScrollView>
        <View style={[styles.footer, { borderTopColor: c.border, backgroundColor: c.pageBg }]}>
          <Button label={sending ? t('sending') : t('send')} icon="send" onPress={() => void send()} busy={sending} />
        </View>
      </KeyboardAvoidingView>
    </SafeAreaView>
  )
}

interface Choice<T> { value: T; label: string; icon?: ReactNode }

// Liste de choix exclusifs (boutons radio accessibles), pour le sujet et pour le rapport
function ChoiceGroup<T extends string | number | null>({ label, options, selected, onSelect, error }: {
  label: string
  options: Choice<T>[]
  selected: T | null
  onSelect: (value: T) => void
  error?: string
}) {
  const c = useTheme()
  return (
    <View style={styles.group} accessibilityRole="radiogroup" accessibilityLabel={label}>
      <Text style={[styles.groupLabel, { color: c.text }]}>{label}</Text>
      <View style={[styles.choices, { borderColor: error ? c.danger : c.controlBorder, backgroundColor: c.cardBg }]}>
        {options.map((o, index) => {
          const checked = selected === o.value
          return (
            <Pressable
              key={String(o.value ?? 'none')}
              onPress={() => onSelect(o.value)}
              accessibilityRole="radio"
              accessibilityState={{ checked }}
              style={({ pressed }) => [
                styles.choice,
                index > 0 && { borderTopColor: c.border, borderTopWidth: StyleSheet.hairlineWidth },
                pressed && { backgroundColor: c.soft },
              ]}
            >
              <View style={[styles.radio, { borderColor: checked ? c.action : c.controlBorder }]}>
                {checked ? <View style={[styles.radioDot, { backgroundColor: c.action }]} /> : null}
              </View>
              {o.icon}
              <Text style={[styles.choiceText, { color: c.text }]}>{o.label}</Text>
            </Pressable>
          )
        })}
      </View>
      {error ? <Text style={[styles.formError, { color: c.danger }]} accessibilityRole="alert">{error}</Text> : null}
    </View>
  )
}

const styles = StyleSheet.create({
  page: { flex: 1 },
  form: { padding: space.xl, gap: space.xl },
  formError: { fontFamily: fonts.medium, fontSize: 15, lineHeight: 22 },
  group: { gap: space.sm },
  groupLabel: { fontFamily: fonts.semibold, fontSize: 16 },
  choices: { borderWidth: 1, borderRadius: radius.control, overflow: 'hidden' },
  choice: { flexDirection: 'row', alignItems: 'center', gap: space.md, paddingHorizontal: space.md, minHeight: touch + 4 },
  radio: { width: 20, height: 20, borderRadius: 10, borderWidth: 2, alignItems: 'center', justifyContent: 'center' },
  radioDot: { width: 10, height: 10, borderRadius: 5 },
  choiceText: { flex: 1, fontFamily: fonts.regular, fontSize: 15, fontVariant: ['tabular-nums'] },
  note: { fontFamily: fonts.regular, fontSize: 13, lineHeight: 19 },
  footer: { paddingHorizontal: space.xl, paddingVertical: space.md, borderTopWidth: StyleSheet.hairlineWidth },
})
