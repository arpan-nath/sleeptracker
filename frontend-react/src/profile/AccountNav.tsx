// src/profile/AccountNav.tsx — navigation « Mon compte » du client React (issue #86), comme _ManageLayout.cshtml :
// profil, mot de passe, double authentification (issue #101), mes données et assistance (issue #109), tous dans React.
// L'assistance affiche le nombre de réponses du support non lues (texte masqué lu par les lecteurs d'écran).
import { useLayoutEffect, useRef, type ReactNode } from 'react'
import { useI18n } from '../i18n/context'
import type { MessageKey } from '../i18n/messages'
import { appRoutes, followLink } from '../router'
import { useSupportUnread } from '../shell/supportUnread'

export type AccountPage = 'profile' | 'password' | 'twoFactor' | 'data' | 'support'

// Icônes de la navigation : SVG inline 20 px, trait currentColor, décoratives (mêmes tracés que _ManageLayout)
const links: Array<{ page: AccountPage; href: string; label: MessageKey; icon: ReactNode }> = [
  { page: 'profile', href: appRoutes.profile, label: 'Profile',
    icon: <><circle cx="12" cy="8" r="4" /><path d="M5 20a7 7 0 0 1 14 0" /></> },
  { page: 'password', href: appRoutes.accountPassword, label: 'Password',
    icon: <><rect x="4" y="11" width="16" height="10" rx="2" /><path d="M8 11V7a4 4 0 0 1 8 0v4" /></> },
  { page: 'twoFactor', href: appRoutes.accountTwoFactor, label: 'Two-factor authentication',
    icon: <><path d="M12 3 4 7v5c0 5 3.5 8.5 8 9 4.5-.5 8-4 8-9V7z" /><path d="m9 12 2 2 4-4" /></> },
  { page: 'data', href: appRoutes.accountData, label: 'My data',
    icon: <><ellipse cx="12" cy="5" rx="8" ry="3" /><path d="M4 5v6c0 1.66 3.58 3 8 3s8-1.34 8-3V5M4 11v6c0 1.66 3.58 3 8 3s8-1.34 8-3v-6" /></> },
  { page: 'support', href: appRoutes.accountSupport, label: 'Support',
    icon: <path d="M21 15a2 2 0 0 1-2 2H7l-4 4V5a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2z" /> },
]

export default function AccountNav({ current }: { current: AccountPage }) {
  const { t } = useI18n()
  const unread = useSupportUnread(true)
  const nav = useRef<HTMLElement>(null)
  // Barre d'onglets défilante (téléphone) : garder l'onglet courant visible sans déplacer le focus, comme _ManageLayout
  useLayoutEffect(() => {
    const element = nav.current
    const active = element?.querySelector<HTMLElement>('[aria-current]')
    if (element && active && element.scrollWidth > element.clientWidth) element.scrollLeft = active.offsetLeft - element.offsetLeft - 8
  }, [current])
  return (
    <aside className="col-12 col-lg-3 st-account__aside">
      <nav className="st-account__nav" aria-label={t('Account navigation')} ref={nav}>
        {links.map((link) => (
          <a key={link.page} className="st-account__link" href={link.href}
             aria-current={link.page === current ? 'page' : undefined}
             onClick={(e) => followLink(e, link.href)}>
            <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2"
                 strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">{link.icon}</svg>
            <span>{t(link.label)}</span>
            {link.page === 'support' && unread > 0 && (
              <span className="st-count">{unread}<span className="visually-hidden"> {t('unread replies')}</span></span>
            )}
          </a>
        ))}
      </nav>
    </aside>
  )
}
