// src/shell/navigation.ts — liens du menu et du pied de page du client React (issue #86), dans l'ordre de
// _Header.cshtml et _Footer.cshtml. Un lien avec « screens » est un écran React (navigation sans rechargement), actif sur
// chacun de ces écrans ; les autres pointent vers l'app Razor, en attendant leur écran React.
import type { MessageKey } from '../i18n/messages'
import { appRoutes, type Screen } from '../router'

export type NavItem = {
  key: string
  href: string
  /** Libellé du menu */
  label: MessageKey
  /** Libellé de la colonne « Naviguer » du pied de page (plus court, comme dans _Footer.cshtml) */
  footerLabel: MessageKey
  /** Écrans React où ce lien est actif (absent : page de l'app Razor) */
  screens?: Screen[]
}

export const navItems: NavItem[] = [
  { key: 'dashboard', href: appRoutes.dashboard, label: 'Dashboard', footerLabel: 'Dashboard', screens: ['dashboard'] },
  { key: 'tracking', href: appRoutes.tracking, label: 'Sleep Log', footerLabel: 'Sleep', screens: ['tracking'] },
  { key: 'habits', href: appRoutes.habits, label: 'Daily Habits', footerLabel: 'Habits', screens: ['habits'] },
  { key: 'reports', href: appRoutes.reports, label: 'Reports', footerLabel: 'Reports', screens: ['reports'] },
  { key: 'articles', href: appRoutes.articles, label: 'Articles', footerLabel: 'Articles', screens: ['articles', 'article'] },
  { key: 'equipment', href: appRoutes.equipment, label: 'Equipment', footerLabel: 'Equipment', screens: ['equipment'] },
]

/** Administration (issue #86) : un seul lien, dans le pied de page seulement (l'en-tête admin n'a pas de liens) ; les
 * sections sont dans le menu latéral (src/admin/AdminLayout.tsx). */
export const adminNavItems: NavItem[] = [
  { key: 'admin', href: appRoutes.admin, label: 'Admin', footerLabel: 'Admin', screens: ['admin'] },
]

/** Menu de Matériel : les liens membres ouvrent leur route pour laisser main.tsx vérifier la connexion. */
export const publicNavItems: NavItem[] = [
  { key: 'dashboard', href: appRoutes.dashboard, label: 'Dashboard', footerLabel: 'Dashboard' },
  { key: 'tracking', href: appRoutes.tracking, label: 'Sleep Log', footerLabel: 'Sleep' },
  { key: 'habits', href: appRoutes.habits, label: 'Daily Habits', footerLabel: 'Habits' },
  { key: 'reports', href: appRoutes.reports, label: 'Reports', footerLabel: 'Reports' },
  { key: 'articles', href: appRoutes.articles, label: 'Articles', footerLabel: 'Articles', screens: ['articles', 'article'] },
  { key: 'equipment', href: appRoutes.equipment, label: 'Equipment', footerLabel: 'Equipment', screens: ['equipment'] },
]
