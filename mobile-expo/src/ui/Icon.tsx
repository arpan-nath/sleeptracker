// src/ui/Icon.tsx — icônes SVG au trait (currentColor du site), 20 px, masquées aux lecteurs d'écran.
import Svg, { Path } from 'react-native-svg'

const paths = {
  plus: 'M12 5v14M5 12h14',
  back: 'M15 18l-6-6 6-6',
  send: 'M5 12h14M13 6l6 6-6 6',
  check: 'M5 13l4 4L19 7',
  chevron: 'M9 18l6-6-6-6',
  report: 'M7 3h7l5 5v13H7zM14 3v5h5M10 13h6M10 17h6',
  chat: 'M4 5h16v11H9l-5 4z',
  signOut: 'M15 17l5-5-5-5M20 12H9M12 4H5v16h7',
} as const

export type IconName = keyof typeof paths

export function Icon({ name, color, size = 20 }: { name: IconName; color: string; size?: number }) {
  return (
    <Svg width={size} height={size} viewBox="0 0 24 24" fill="none" accessible={false} importantForAccessibility="no-hide-descendants">
      <Path d={paths[name]} stroke={color} strokeWidth={1.8} strokeLinecap="round" strokeLinejoin="round" />
    </Svg>
  )
}
