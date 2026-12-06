// Client React, servi sous /app/. En développement, Vite ne relaie vers l'app ASP.NET que ce dont le client a besoin
// (issue #86) : même origine, donc les cookies de connexion fonctionnent sans CORS. Les pages Razor (/Dashboard,
// /Tracking…) ne sont pas relayées : elles restent sur le port du backend, pour ne jamais passer pour des écrans React.
// Voir frontend-react/README.md.
import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

const backend = process.env.SLEEPTRACK_BACKEND ?? 'http://localhost:5175'

// /api et /hubs (SignalR) ; OpenID Connect (/connect, /.well-known) ; écrans d'authentification partagés (/Identity) et
// leur choix de langue (/Culture) ; ressources de ces écrans et images de fond (/css, /js, /lib, /img, favicon).
const relayed = ['api', 'hubs', 'connect', '\\.well-known', 'Identity', 'Culture', 'css', 'js', 'lib', 'img', 'favicon\\.ico']

export default defineConfig({
  base: '/app/',
  plugins: [react()],
  server: {
    port: 5173,
    strictPort: true,
    proxy: {
      [`^/(${relayed.join('|')})(/|\\?|$)`]: { target: backend, ws: true },
    },
    // Les feuilles de style partagées sont celles de l'app Razor (backend-dotnet/…/wwwroot/css)
    fs: { allow: ['..'] },
  },
})
