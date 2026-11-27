// src/main.tsx — point d'entrée du client React.
// Styles dans l'ordre du CLAUDE.md : Bootstrap (index.html), tokens, composants, en-tête, page.
// Ce sont les fichiers de l'app Razor eux-mêmes : une seule source pour les tokens et le tableau de bord.
import '../../backend-dotnet/sleeptracker/sleeptracker/wwwroot/css/variables.css'
import '../../backend-dotnet/sleeptracker/sleeptracker/wwwroot/css/components.css'
import '../../backend-dotnet/sleeptracker/sleeptracker/wwwroot/css/layout.css'
import '../../backend-dotnet/sleeptracker/sleeptracker/wwwroot/css/pages/dashboard.css'
import './styles/app.css'

import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import App from './App.tsx'
import { I18nProvider } from './i18n/I18nProvider.tsx'

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <I18nProvider>
      <App />
    </I18nProvider>
  </StrictMode>,
)
