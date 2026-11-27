// Client React du tableau de bord, servi sous /app/. En développement, tout le reste (/api, /hubs, /Identity,
// /Tracking…) est relayé vers l'app ASP.NET : même origine, donc le cookie de session fonctionne sans CORS.
// Voir frontend-react/README.md.
import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

const backend = process.env.SLEEPTRACK_BACKEND ?? 'http://localhost:5175'

export default defineConfig({
  base: '/app/',
  plugins: [react()],
  server: {
    port: 5173,
    strictPort: true,
    proxy: {
      // Tout chemin hors de /app/ : API, hub SignalR (WebSocket), pages Identity et Razor, fichiers statiques
      '^/(?!app(/|$)).*': { target: backend, ws: true },
    },
    // Les feuilles de style partagées sont celles de l'app Razor (backend-dotnet/…/wwwroot/css)
    fs: { allow: ['..'] },
  },
})
