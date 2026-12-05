// src/dashboard/routes.ts — pages de l'app Razor vers lesquelles pointe le client React
// (les écrans React eux-mêmes sont dans src/router.ts).
// Même origine que le client (proxy Vite en développement) : chemins relatifs à la racine.
export const backendRoutes = {
  home: '/',
  habits: '/Tracking/Habits',
  reports: '/Reports',
  articles: '/Articles',
  equipmentMerchant: (id: number) => '/Equipment/' + id + '/merchant',
  // Menu du compte et pied de page (issue #86), mêmes liens que _Header.cshtml et _Footer.cshtml
  profile: '/Identity/Account/Manage',
  writerApplication: '/WriterApplications',
  writerArticles: '/Writer/Articles',
  admin: '/Admin',
  privacy: '/Home/Privacy',
} as const
