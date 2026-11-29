// src/dashboard/routes.ts — pages de l'app Razor vers lesquelles pointe le client React
// (les écrans React eux-mêmes sont dans src/router.ts).
// Même origine que le client (proxy Vite en développement) : chemins relatifs à la racine.
export const backendRoutes = {
  home: '/',
  habits: '/Tracking/Habits',
  articles: '/Articles',
  equipment: '/Equipment',
} as const
