// src/dashboard/routes.ts — destinations MVC encore accessibles depuis le client React
// (les écrans React eux-mêmes sont dans src/router.ts).
// Même origine que le client (proxy Vite en développement) : chemins relatifs à la racine.
export const backendRoutes = {
  home: '/',
  habits: '/Tracking/Habits',
  reports: '/Reports',
  articles: '/Articles',
  equipmentMerchant: (id: number) => '/api/equipment/' + id + '/merchant',
  // Réglages non migrés de la section compte
  accountPassword: '/Identity/Account/Manage/ChangePassword',
  accountTwoFactor: '/Identity/Account/Manage/TwoFactorAuthentication',
  accountData: '/Identity/Account/Manage/PersonalData',
  writerArticles: '/Writer/Articles',
  admin: '/Admin',
  privacy: '/Home/Privacy',
} as const
