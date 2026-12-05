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
import { ensureSignedIn, userManager } from './auth/auth'
import { I18nProvider } from './i18n/I18nProvider.tsx'
import { appRoutes } from './router'
import SignInError from './SignInError.tsx'

const root = createRoot(document.getElementById('root')!)
const render = (content: ReactNode) =>
  root.render(
    <StrictMode>
      <I18nProvider>{content}</I18nProvider>
    </StrictMode>,
  )

// Le catalogue Matériel reste public, comme sa page MVC ; les autres écrans exigent un jeton.
const path = window.location.pathname.replace(/\/+$/, '')
if (path === appRoutes.equipment.replace(/\/+$/, '')) {
  userManager.getUser()
    .then((user) => render(<App publicMode={!user || user.expired} />))
    .catch(() => render(<App publicMode />))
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
