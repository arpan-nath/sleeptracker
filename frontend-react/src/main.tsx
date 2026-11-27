// src/main.tsx — point d'entrée du client React : connexion (OpenID Connect), puis le tableau de bord.
// Styles dans l'ordre du CLAUDE.md : Bootstrap (index.html), tokens, composants, en-tête, page.
// Ce sont les fichiers de l'app Razor eux-mêmes : une seule source pour les tokens et le tableau de bord.
import '../../backend-dotnet/sleeptracker/sleeptracker/wwwroot/css/variables.css'
import '../../backend-dotnet/sleeptracker/sleeptracker/wwwroot/css/components.css'
import '../../backend-dotnet/sleeptracker/sleeptracker/wwwroot/css/layout.css'
import '../../backend-dotnet/sleeptracker/sleeptracker/wwwroot/css/pages/dashboard.css'
import './styles/app.css'

import { StrictMode, type ReactNode } from 'react'
import { createRoot } from 'react-dom/client'
import App from './App.tsx'
import { ensureSignedIn } from './auth/auth'
import { I18nProvider } from './i18n/I18nProvider.tsx'
import SignInError from './SignInError.tsx'

const root = createRoot(document.getElementById('root')!)
const render = (content: ReactNode) =>
  root.render(
    <StrictMode>
      <I18nProvider>{content}</I18nProvider>
    </StrictMode>,
  )

// Connexion d'abord (jeton d'accès en mémoire), puis le tableau de bord
ensureSignedIn()
  .then((signedIn) => {
    if (signedIn) render(<App />)
  })
  .catch((error: unknown) => {
    console.warn('Connexion impossible', error)
    render(<SignInError />)
  })
