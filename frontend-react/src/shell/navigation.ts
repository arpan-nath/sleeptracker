// src/shell/navigation.ts — liens du menu et du pied de page du client React (issue #86), dans l'ordre de
// _Header.cshtml et _Footer.cshtml. Un lien avec « screen » est un écran React (navigation sans rechargement) ;
// les autres pointent vers l'app Razor, en attendant leur écran React.
import { backendRoutes } from '../dashboard/routes'
import type { MessageKey } from '../i18n/messages'
import { appRoutes, type Screen } from '../router'

export type NavItem = {
  key: string
  href: string
  /** Libellé du menu */
  label: MessageKey
  /** Libellé de la colonne « Naviguer » du pied de page (plus court, comme dans _Footer.cshtml) */
  footerLabel: MessageKey
  screen?: Screen
}

export const navItems: NavItem[] = [
  { key: 'dashboard', href: appRoutes.dashboard, label: 'Dashboard', footerLabel: 'Dashboard', screen: 'dashboard' },
  { key: 'tracking', href: appRoutes.tracking, label: 'Sleep Log', footerLabel: 'Sleep', screen: 'tracking' },
  { key: 'habits', href: appRoutes.habits, label: 'Daily Habits', footerLabel: 'Habits', screen: 'habits' },
  { key: 'reports', href: backendRoutes.reports, label: 'Reports', footerLabel: 'Reports' },
  { key: 'articles', href: backendRoutes.articles, label: 'Articles', footerLabel: 'Articles' },
  { key: 'equipment', href: backendRoutes.equipment, label: 'Equipment', footerLabel: 'Equipment' },
]
