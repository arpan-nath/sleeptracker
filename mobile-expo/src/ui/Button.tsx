// src/ui/Button.tsx — boutons de l'app, équivalents de .btn-st (primaire) et .btn-st-ghost (secondaire).
import { ActivityIndicator, Pressable, StyleSheet, Text, View } from 'react-native'
import { Icon, type IconName } from './Icon'
import { fonts, radius, space, touch, useTheme } from './theme'

interface Props {
  label: string
  onPress: () => void
  variant?: 'primary' | 'ghost'
  icon?: IconName
  busy?: boolean
  disabled?: boolean
  accessibilityHint?: string
}

export function Button({ label, onPress, variant = 'primary', icon, busy, disabled, accessibilityHint }: Props) {
  const c = useTheme()
  const primary = variant === 'primary'
  const inactive = disabled || busy
  const fg = primary ? c.onAction : c.link
  return (
    <Pressable
      onPress={onPress}
      disabled={inactive}
      accessibilityRole="button"
      accessibilityLabel={label}
      accessibilityHint={accessibilityHint}
      accessibilityState={{ disabled: !!inactive, busy: !!busy }}
      style={({ pressed }) => [
        styles.base,
        primary
          ? { backgroundColor: pressed ? c.actionPressed : c.action }
          : { backgroundColor: pressed ? c.soft : 'transparent', borderColor: c.controlBorder, borderWidth: 1 },
        inactive && styles.inactive,
      ]}
    >
      <View style={styles.row}>
        {busy ? <ActivityIndicator color={fg} /> : icon ? <Icon name={icon} color={fg} /> : null}
        <Text style={[styles.label, { color: fg }]} numberOfLines={2}>{label}</Text>
      </View>
    </Pressable>
  )
}

const styles = StyleSheet.create({
  base: { minHeight: touch, borderRadius: radius.control, paddingHorizontal: space.lg, justifyContent: 'center' },
  row: { flexDirection: 'row', alignItems: 'center', justifyContent: 'center', gap: space.sm },
  label: { fontFamily: fonts.semibold, fontSize: 16, textAlign: 'center', flexShrink: 1 },
  inactive: { opacity: 0.6 },
})
