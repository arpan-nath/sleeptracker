// src/dashboard/routes.ts — pages de l'app Razor vers lesquelles pointe le tableau de bord React.
// Même origine que le client (proxy Vite en développement) : chemins relatifs à la racine.
export const backendRoutes = {
  home: '/',
  tracking: '/Tracking',
  habits: '/Tracking/Habits',
  articles: '/Articles',
  equipment: '/Equipment',
  editNight: (id: number) => `/Tracking?edit=${id}`,
} as const
