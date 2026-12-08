// src/ui/theme.ts — jetons de l'app mobile, repris de documentation/templates/shared/variables.css (clair et sombre).
// React Native ne lit pas les variables CSS : tout changement de jeton se fait dans les deux fichiers.
import { useColorScheme } from 'react-native'

const light = {
  pageBg: '#fff6ef', // --color-sleep-50, haut du dégradé --st-page-bg
  cardBg: '#ffffff', // --bs-secondary-bg
  border: '#e9e6ef', // --bs-border-color
  text: '#2d3748', // --bs-body-color
  muted: '#4a5568', // --st-muted
  subtle: '#5f6673', // --st-subtle
  soft: '#f5f3ff', // --st-soft
  controlBorder: '#d9d4e2', // --st-control-border
  brand: '#d9603b', // --st-brand (logo, accents)
  action: '#b04524', // --st-brand-strong (fonds de bouton, liens en clair)
  actionPressed: '#963a1d', // --st-brand-strong-hover
  onAction: '#ffffff', // --st-on-brand
  link: '#b04524', // --bs-link-color
  data: '#7c5cdb', // --st-data
  danger: '#b42318',
  focus: 'rgba(176, 69, 36, 0.4)', // --bs-focus-ring-color
  shadow: 'rgba(217, 100, 67, 0.08)',
  bubbleMine: '#b04524',
  onBubbleMine: '#ffffff',
}

type Palette = typeof light

const dark: Palette = {
  pageBg: '#12141c', // --bs-body-bg sombre
  cardBg: '#1a1d28',
  border: '#2a2f3d',
  text: '#e5e7eb',
  muted: '#a0aec0',
  subtle: '#7c8799',
  soft: '#242838',
  controlBorder: '#3a4052',
  brand: '#d9603b',
  action: '#b04524',
  actionPressed: '#963a1d',
  onAction: '#ffffff',
  link: '#e8805e', // --st-night-accent, lisible sur fond sombre
  data: '#9d86f2',
  danger: '#f97066',
  focus: 'rgba(217, 96, 59, 0.5)',
  shadow: 'rgba(0, 0, 0, 0.25)',
  bubbleMine: '#b04524',
  onBubbleMine: '#ffffff',
}

export const fonts = {
  regular: 'Inter_400Regular',
  medium: 'Inter_500Medium',
  semibold: 'Inter_600SemiBold',
  bold: 'Inter_700Bold',
  brand: 'Fraunces_700Bold', // titres seulement, jamais les chiffres
}

/** Échelle de base : 16 px (taille du site à partir de 768 px, lisible au téléphone). */
export const space = { xs: 4, sm: 8, md: 12, lg: 16, xl: 24, xxl: 32 }
export const radius = { control: 12, card: 16, pill: 999 }
export const touch = 44 // --st-touch

export function useTheme(): Palette {
  return useColorScheme() === 'dark' ? dark : light
}

export type { Palette }
