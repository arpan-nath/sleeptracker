// src/main.tsx — point d'entrée du client React : catalogue public, puis connexion pour les écrans membres.
// Les styles communs viennent de l'app MVC ; chaque écran charge sa feuille partagée au moment de l'affichage.
import '../../backend-dotnet/sleeptracker/sleeptracker/wwwroot/css/variables.css'
import '../../backend-dotnet/sleeptracker/sleeptracker/wwwroot/css/components.css'
import '../../backend-dotnet/sleeptracker/sleeptracker/wwwroot/css/layout.css'
import './styles/app.css'
// Essai « verre » (option B) : propre au client React, avant les feuilles d'écran mais plus précise qu'elles (.st-glass)
import './glass/glass.css'

import { StrictMode, type ReactNode } from 'react'
import { createRoot } from 'react-dom/client'
import App from './App.tsx'
import { ensureSignedIn, signIn, userManager } from './auth/auth'
import { I18nProvider } from './i18n/I18nProvider.tsx'
import { appRoutes, articleSlugOf, screenOf } from './router'
import SignInError from './SignInError.tsx'

const root = createRoot(document.getElementById('root')!)
const render = (content: ReactNode) =>
  root.render(
    <StrictMode>
      <I18nProvider>{content}</I18nProvider>
    </StrictMode>,
  )

/**
 * Le navigateur a-t-il déjà une session de l'app (cookie de la page de connexion) ? Le jeton du client vit en mémoire
 * seulement : après un chargement complet de la page, c'est la seule façon de savoir qu'un membre est connecté.
 * En cas de doute (réseau, erreur), non : le catalogue reste visible en mode visiteur.
 */
async function hasAppSession(): Promise<boolean> {
  try {
    const response = await fetch('/api/account/session', { credentials: 'same-origin', headers: { Accept: 'application/json' } })
    return response.ok && ((await response.json()) as { signedIn?: boolean }).signedIn === true
  } catch {
    return false
  }
}

// Articles et matériel sont publics dans les deux interfaces, comme la page 404 ; les autres écrans exigent un jeton.
const path = window.location.pathname.replace(/\/+$/, '')
const entry = path === appRoutes.dashboard.replace(/\/+$/, '')
const showVisitor = () => {
  // L’entrée de l’app reste accueillante après déconnexion ; les liens membres explicites exigent la connexion.
  if (entry) window.history.replaceState(null, '', appRoutes.home)
  render(<App publicMode />)
}
const notFound = screenOf(path) === 'notFound' && path !== `${appRoutes.dashboard}callback`
if (entry || path === appRoutes.home || path === appRoutes.privacy || path === appRoutes.equipment || path === appRoutes.articles || articleSlugOf(path) !== null || notFound) {
  userManager.getUser()
    .then(async (user) => {
      if (user && !user.expired) {
        render(<App />)
      } else if (await hasAppSession()) {
        // Membre déjà connecté (nouvel onglet, lien « Matériel » de l'app Razor) : connexion OpenID Connect sans mot de
        // passe, puis retour sur cette page avec son menu de membre (issue #86)
        await signIn()
      } else {
        showVisitor()
      }
    })
    .catch(showVisitor)
} else {
  ensureSignedIn()
    .then((signedIn) => {
      if (signedIn) render(<App />)
    })
    .catch((error: unknown) => {
      console.warn('Connexion impossible', error)
      render(<SignInError />)
    })
}
