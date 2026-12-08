// src/app/_layout.tsx — racine de l'app : polices du site (Inter, Fraunces), langue, session et temps réel.
// Sans session, l'écran de connexion remplace la navigation.
import { Fraunces_700Bold } from '@expo-google-fonts/fraunces'
import { Inter_400Regular, Inter_500Medium, Inter_600SemiBold, Inter_700Bold, useFonts } from '@expo-google-fonts/inter'
import { Stack } from 'expo-router'
import { StatusBar } from 'expo-status-bar'
import { useColorScheme } from 'react-native'
import { SafeAreaProvider } from 'react-native-safe-area-context'
import { AuthProvider, useAuth } from '../auth/AuthProvider'
import { I18nProvider, useI18n } from '../i18n/i18n'
import { SupportLiveProvider } from '../realtime/SupportLiveProvider'
import { SignInScreen } from '../screens/SignInScreen'
import { Loading, Page } from '../ui/Screen'
import { fonts, useTheme } from '../ui/theme'

export default function RootLayout() {
  const [loaded] = useFonts({ Inter_400Regular, Inter_500Medium, Inter_600SemiBold, Inter_700Bold, Fraunces_700Bold })
  const scheme = useColorScheme()
  return (
    <SafeAreaProvider>
      <StatusBar style={scheme === 'dark' ? 'light' : 'dark'} />
      <I18nProvider>
        <AuthProvider>
          {loaded ? <Gate /> : <Page><Loading /></Page>}
        </AuthProvider>
      </I18nProvider>
    </SafeAreaProvider>
  )
}

function Gate() {
  const { status } = useAuth()
  if (status === 'loading') return <Page><Loading /></Page>
  if (status === 'signedOut') return <SignInScreen />
  return (
    <SupportLiveProvider enabled>
      <Navigation />
    </SupportLiveProvider>
  )
}

function Navigation() {
  const c = useTheme()
  const { t } = useI18n()
  return (
    <Stack
      screenOptions={{
        headerStyle: { backgroundColor: c.pageBg },
        headerTintColor: c.link,
        headerTitleStyle: { fontFamily: fonts.semibold, color: c.text },
        headerShadowVisible: false,
        headerBackTitle: t('back'),
        contentStyle: { backgroundColor: c.pageBg },
      }}
    >
      <Stack.Screen name="index" options={{ title: t('ticketsTitle'), headerShown: false }} />
      <Stack.Screen name="new" options={{ title: t('newTicket'), presentation: 'modal' }} />
      <Stack.Screen name="ticket/[id]" options={{ title: '' }} />
      <Stack.Screen name="callback" options={{ headerShown: false }} />
    </Stack>
  )
}
