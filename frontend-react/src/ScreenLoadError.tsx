// src/ScreenLoadError.tsx — chargement et échec des écrans chargés à la demande (issue #69). Pendant le téléchargement
// du fichier d'un écran, ou s'il ne se télécharge pas (connexion coupée, ancienne version de la page après un
// déploiement), la coque affiche le titre de l'écran (seul <h1> de la page) et un message ; en cas d'échec, un bouton
// recharge la page, ce qui récupère la version à jour des fichiers.
import { Component, useEffect, type ReactNode } from 'react'
import { useI18n } from './i18n/context'
import type { MessageKey } from './i18n/messages'

type Props = { heading: MessageKey; children: ReactNode }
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
    return this.state.failed ? <LoadFailed heading={this.props.heading} /> : this.props.children
  }
}

/** Région de statut de la coque (App.tsx), toujours présente et vide : un lecteur d'écran annonce le texte qu'on y ajoute,
 *  alors qu'une région insérée déjà remplie n'est pas toujours annoncée. */
export const appStatusId = 'st-app-status'

export function ScreenLoading({ heading }: { heading: MessageKey }) {
  const { t } = useI18n()
  const message = t('Loading…')
  // Après l'affichage : la région existe déjà et le texte y arrive comme une mise à jour ; effacé à la fin du chargement
  useEffect(() => {
    const status = document.getElementById(appStatusId)
    if (!status) return
    status.textContent = message
    return () => { status.textContent = '' }
  }, [message])
  return (
    <div className="container-xxl st-app-screen">
      <h1 className="st-app-screen__title">{t(heading)}</h1>
      <p className="st-app-state" aria-hidden="true">{message}</p>
    </div>
  )
}

function LoadFailed({ heading }: { heading: MessageKey }) {
  const { t } = useI18n()
  return (
    <div className="container-xxl st-app-screen">
      <h1 className="st-app-screen__title">{t(heading)}</h1>
      <div className="st-app-state st-app-state--error" role="alert">
        <p>{t('This page could not be loaded. Check your connection, then reload the page.')}</p>
        <button type="button" className="btn btn-st" onClick={() => window.location.reload()}>
          {t('Reload the page')}
        </button>
      </div>
    </div>
  )
}
