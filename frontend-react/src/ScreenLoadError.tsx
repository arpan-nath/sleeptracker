// src/ScreenLoadError.tsx — filet des écrans chargés à la demande (issue #69). Si le fichier d'un écran ne se télécharge
// pas (connexion coupée, ou ancienne version de la page après un déploiement), on affiche un message et un bouton de
// rechargement plutôt qu'une page blanche. Recharger la page récupère la version à jour des fichiers.
import { Component, type ReactNode } from 'react'
import { useI18n } from './i18n/context'

type Props = { children: ReactNode }
type State = { failed: boolean }

export default class ScreenLoadError extends Component<Props, State> {
  state: State = { failed: false }

  static getDerivedStateFromError(): State {
    return { failed: true }
  }

  componentDidCatch(error: unknown) {
    console.warn('Écran impossible à charger', error)
  }

  render() {
    return this.state.failed ? <LoadFailed /> : this.props.children
  }
}

function LoadFailed() {
  const { t } = useI18n()
  return (
    <div className="container-xxl py-4">
      <div className="st-app-state st-app-state--error" role="alert">
        <p>{t('This page could not be loaded. Check your connection, then reload the page.')}</p>
        <button type="button" className="btn btn-st-ghost" onClick={() => window.location.reload()}>
          {t('Reload the page')}
        </button>
      </div>
    </div>
  )
}
