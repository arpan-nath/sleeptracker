// src/screens/SignInScreen.tsx — accueil sans session : la connexion se fait sur la page du site, dans le navigateur.
import { StyleSheet, Text, View } from 'react-native'
import { SafeAreaView } from 'react-native-safe-area-context'
import { useAuth } from '../auth/AuthProvider'
import { useI18n } from '../i18n/i18n'
import { Button } from '../ui/Button'
import { fonts, space, useTheme } from '../ui/theme'

export function SignInScreen() {
  const c = useTheme()
  const { t } = useI18n()
  const { signIn, busy, error } = useAuth()
  return (
    <SafeAreaView style={[styles.page, { backgroundColor: c.pageBg }]}>
      <Text style={[styles.brand, { color: c.brand }]} accessibilityRole="text">{t('appName')}</Text>
      <View style={styles.body}>
        <Text style={[styles.title, { color: c.text }]} accessibilityRole="header">{t('signInTitle')}</Text>
        <Text style={[styles.lead, { color: c.muted }]}>{t('signInLead')}</Text>
        {error ? (
          <Text style={[styles.error, { color: c.danger }]} accessibilityRole="alert">
            {t(error === 'unreachable' ? 'signInUnreachable' : 'signInFailed')}
          </Text>
        ) : null}
        <Button label={busy ? t('signingIn') : t('signIn')} onPress={() => void signIn()} busy={busy} />
      </View>
      <Text style={[styles.note, { color: c.subtle }]}>{t('medicalNote')}</Text>
    </SafeAreaView>
  )
}

const styles = StyleSheet.create({
  page: { flex: 1, paddingHorizontal: space.xl, paddingVertical: space.lg, justifyContent: 'space-between' },
  brand: { fontFamily: fonts.brand, fontSize: 22, marginTop: space.lg },
  body: { gap: space.lg, maxWidth: 480, width: '100%', alignSelf: 'center' },
  title: { fontFamily: fonts.brand, fontSize: 34, lineHeight: 40, letterSpacing: -0.5 },
  lead: { fontFamily: fonts.regular, fontSize: 17, lineHeight: 26 },
  error: { fontFamily: fonts.medium, fontSize: 15, lineHeight: 22 },
  note: { fontFamily: fonts.regular, fontSize: 13, lineHeight: 19, textAlign: 'center' },
})
