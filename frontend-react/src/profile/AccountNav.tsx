// src/profile/AccountNav.tsx — navigation « Mon compte » du client React (issue #86), comme _ManageLayout.cshtml :
// profil, mot de passe et mes données dans React ; la double authentification reste dans les pages Identity, ouverte
// avec un ReturnUrl vers l'écran courant pour que son header et sa navigation ramènent dans React (issue #92).
import type { ReactNode } from 'react'
import { backendRoutes } from '../dashboard/routes'
import { useI18n } from '../i18n/context'
import type { MessageKey } from '../i18n/messages'
import { appRoutes, followLink } from '../router'

export type AccountPage = 'profile' | 'password' | 'data'

// Icônes de la navigation : SVG inline 20 px, trait currentColor, décoratives (mêmes tracés que _ManageLayout)
const links: Array<{ page: AccountPage | '2fa'; href: string; label: MessageKey; react: boolean; icon: ReactNode }> = [
  { page: 'profile', href: appRoutes.profile, label: 'Profile', react: true,
    icon: <><circle cx="12" cy="8" r="4" /><path d="M5 20a7 7 0 0 1 14 0" /></> },
  { page: 'password', href: appRoutes.accountPassword, label: 'Password', react: true,
    icon: <><rect x="4" y="11" width="16" height="10" rx="2" /><path d="M8 11V7a4 4 0 0 1 8 0v4" /></> },
  { page: '2fa', href: backendRoutes.accountTwoFactor, label: 'Two-factor authentication', react: false,
    icon: <><path d="M12 3 4 7v5c0 5 3.5 8.5 8 9 4.5-.5 8-4 8-9V7z" /><path d="m9 12 2 2 4-4" /></> },
  { page: 'data', href: appRoutes.accountData, label: 'My data', react: true,
    icon: <><ellipse cx="12" cy="5" rx="8" ry="3" /><path d="M4 5v6c0 1.66 3.58 3 8 3s8-1.34 8-3V5M4 11v6c0 1.66 3.58 3 8 3s8-1.34 8-3v-6" /></> },
]

// Écran React où revenir depuis la page Identity de la double authentification
const returnTo: Record<AccountPage, string> = {
  profile: appRoutes.profile, password: appRoutes.accountPassword, data: appRoutes.accountData,
}

export default function AccountNav({ current }: { current: AccountPage }) {
  const { t } = useI18n()
  const href = (link: (typeof links)[number]) =>
    link.react ? link.href : link.href + '?ReturnUrl=' + encodeURIComponent(returnTo[current])
  return (
    <aside className="col-12 col-lg-3 st-account__aside">
      <nav className="st-account__nav" aria-label={t('Account navigation')}>
        {links.map((link) => (
          <a key={link.page} className="st-account__link" href={href(link)}
             aria-current={link.page === current ? 'page' : undefined}
             onClick={link.react ? (e) => followLink(e, link.href) : undefined}>
            <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2"
                 strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">{link.icon}</svg>
            <span>{t(link.label)}</span>
          </a>
        ))}
      </nav>
    </aside>
  )
}
