// src/ui/Screen.tsx — fond de page, marges sûres et états communs (chargement, erreur avec nouvel essai).
import type { ReactNode } from 'react'
import { ActivityIndicator, StyleSheet, Text, View } from 'react-native'
import { useI18n } from '../i18n/i18n'
import { Button } from './Button'
import { fonts, space, useTheme } from './theme'

export function Loading() {
  const c = useTheme()
  return <View style={styles.center}><ActivityIndicator color={c.brand} size="large" /></View>
}

export function LoadError({ message, onRetry }: { message: string; onRetry?: () => void }) {
  const c = useTheme()
  const { t } = useI18n()
  return (
    <View style={styles.center}>
      <Text style={[styles.message, { color: c.text }]} accessibilityRole="alert">{message}</Text>
      {onRetry ? <Button label={t('retry')} onPress={onRetry} variant="ghost" /> : null}
    </View>
  )
}

export function Page({ children }: { children: ReactNode }) {
  const c = useTheme()
  return <View style={[styles.page, { backgroundColor: c.pageBg }]}>{children}</View>
}

const styles = StyleSheet.create({
  page: { flex: 1 },
  center: { flex: 1, alignItems: 'center', justifyContent: 'center', padding: space.xl, gap: space.lg },
  message: { fontFamily: fonts.regular, fontSize: 16, lineHeight: 24, textAlign: 'center', maxWidth: 420 },
})
