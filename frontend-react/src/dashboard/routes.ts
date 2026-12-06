// src/dashboard/routes.ts — destinations MVC encore accessibles depuis le client React
// (les écrans React eux-mêmes sont dans src/router.ts).
// Même origine que le client (proxy Vite en développement) : chemins relatifs à la racine.
export const backendRoutes = {
  home: '/',
  habits: '/Tracking/Habits',
  reports: '/Reports',
  articles: '/Articles',
  equipmentMerchant: (id: number) => '/api/equipment/' + id + '/merchant',
  // Double authentification : pages Identity partagées (écrans de connexion)
  accountTwoFactor: '/Identity/Account/Manage/TwoFactorAuthentication',
  writerArticles: '/Writer/Articles',
  admin: '/Admin',
  privacy: '/Home/Privacy',
} as const
