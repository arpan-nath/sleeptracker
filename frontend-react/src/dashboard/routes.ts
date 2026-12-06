// src/dashboard/routes.ts — destinations hors des écrans React encore utilisées par le client : API des liens marchands
// et pages Identity partagées (exception d'authentification). Les écrans React sont dans src/router.ts.
// Même origine que le client (proxy Vite en développement) : chemins relatifs à la racine.
export const backendRoutes = {
  equipmentMerchant: (id: number) => '/api/equipment/' + id + '/merchant',
  // Double authentification : pages Identity partagées (écrans de connexion)
  accountTwoFactor: '/Identity/Account/Manage/TwoFactorAuthentication',
} as const
