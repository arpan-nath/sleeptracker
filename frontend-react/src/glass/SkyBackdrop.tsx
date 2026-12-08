// src/glass/SkyBackdrop.tsx — fond photo des écrans React (essai « verre », option B) : matin, après-midi ou nuit
// selon l'heure (sky.ts). Rendu une seule fois par App.tsx : il reste en place d'un écran à l'autre. Décoratif : aucune information, masqué aux lecteurs d'écran. Une couche n'est rendue (et sa photo
// téléchargée) que si elle est visible ; pendant un fondu, la photo d'arrivée passe au-dessus de celle de départ.
import type { CSSProperties } from 'react'
import { useTheme } from '../theme'
import { moments, skyForTheme, useSky } from './sky'

export default function SkyBackdrop() {
  const theme = useTheme()
  const { from, to, progress } = skyForTheme(useSky(), theme)
  return (
    <div className="st-sky" aria-hidden="true">
      {moments.map((moment) => {
        const opacity = moment === to ? progress : moment === from && progress < 1 ? 1 : 0
        if (opacity === 0) return null
        const style: CSSProperties = { opacity, zIndex: moment === to ? 2 : 1 }
        return <div key={moment} className={`st-sky__layer st-sky__layer--${moment}`} style={style} />
      })}
    </div>
  )
}
