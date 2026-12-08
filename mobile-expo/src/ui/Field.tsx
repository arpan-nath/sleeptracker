// src/ui/Field.tsx — champ de saisie avec libellé, aide, compteur et erreur annoncée aux lecteurs d'écran.
import { useState } from 'react'
import { StyleSheet, Text, TextInput, View, type TextInputProps } from 'react-native'
import { useI18n } from '../i18n/i18n'
import { fonts, radius, space, touch, useTheme } from './theme'

interface Props extends Omit<TextInputProps, 'style'> {
  label: string
  hint?: string
  error?: string
  maxLength: number
  value: string
}

export function Field({ label, hint, error, maxLength, value, multiline, ...input }: Props) {
  const c = useTheme()
  const { t } = useI18n()
  const [focused, setFocused] = useState(false)
  const left = maxLength - value.length
  return (
    <View style={styles.wrap}>
      <Text style={[styles.label, { color: c.text }]}>{label}</Text>
      {hint ? <Text style={[styles.hint, { color: c.muted }]}>{hint}</Text> : null}
      <TextInput
        {...input}
        value={value}
        multiline={multiline}
        maxLength={maxLength}
        accessibilityLabel={label}
        accessibilityHint={[hint, error].filter(Boolean).join('. ') || undefined}
        placeholderTextColor={c.subtle}
        selectionColor={c.brand}
        cursorColor={c.brand}
        onFocus={(e) => { setFocused(true); input.onFocus?.(e) }}
        onBlur={(e) => { setFocused(false); input.onBlur?.(e) }}
        style={[
          styles.input,
          multiline && styles.multiline,
          {
            color: c.text, backgroundColor: c.cardBg,
            borderColor: error ? c.danger : focused ? c.action : c.controlBorder,
            borderWidth: focused || error ? 2 : 1,
          },
        ]}
      />
      <View style={styles.foot}>
        {error ? (
          <Text style={[styles.error, { color: c.danger }]} accessibilityLiveRegion="polite" accessibilityRole="alert">{error}</Text>
        ) : <View />}
        {left <= Math.min(200, maxLength / 4) ? (
          <Text style={[styles.count, { color: c.muted }]}>{t('charactersLeft', { count: left })}</Text>
        ) : null}
      </View>
    </View>
  )
}

const styles = StyleSheet.create({
  wrap: { gap: space.xs },
  label: { fontFamily: fonts.semibold, fontSize: 16 },
  hint: { fontFamily: fonts.regular, fontSize: 14, lineHeight: 20 },
  input: {
    minHeight: touch, borderRadius: radius.control, paddingHorizontal: space.md, paddingVertical: space.sm,
    fontFamily: fonts.regular, fontSize: 16,
  },
  multiline: { minHeight: 140, textAlignVertical: 'top', paddingTop: space.md },
  foot: { flexDirection: 'row', justifyContent: 'space-between', gap: space.sm },
  error: { fontFamily: fonts.medium, fontSize: 14, flexShrink: 1 },
  count: { fontFamily: fonts.regular, fontSize: 13, fontVariant: ['tabular-nums'] },
})
