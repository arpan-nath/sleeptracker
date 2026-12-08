// src/shell/UserMenu.tsx — menu du compte du client React (issue #86), comme celui de _Header.cshtml : nom, puis dans
// l'espace usager « Devenir rédacteur », « Mes articles » (rédacteurs) et « Mon profil » ; dans l'administration (ou pour
// un compte sans espace usager) « Sécurité du compte » (page Identity partagée). « Passer à l'administration » ou
// « Passer à l'espace usager » pour un compte qui a les deux, puis « Se déconnecter ».
// Menu déroulant sans Bootstrap JS : mêmes classes que le MVC (dropdown-menu.show pour l'ouvrir), Échap et clic à
// l'extérieur ferment, flèches haut / bas parcourent les liens.
import { useEffect, useId, useRef, useState, type KeyboardEvent, type MouseEvent } from 'react'
import { signOut } from '../auth/auth'
import { useI18n } from '../i18n/context'
import { appRoutes, followLink, useLocation } from '../router'
import { useAccountAccess } from './accountAccess'
import { useSupportUnread } from './supportUnread'

/**
 * Sécurité du compte d'un administrateur : page Identity partagée par les deux interfaces. Elle reçoit l'écran React
 * courant comme ReturnUrl (issue #92) : son header et sa navigation ramènent alors dans React, pas vers /Admin (404 Vite).
 */
const accountSecurity = '/Identity/Account/Manage/ChangePassword'

export default function UserMenu({ adminSpace = false }: { adminSpace?: boolean }) {
  const { t } = useI18n()
  // Droits inconnus (chargement, échec) : ni « Mes articles » ni l'administration ; le serveur reste la source de vérité
  const access = useAccountAccess()
  const { pathname, search } = useLocation()
  const securityHref = `${accountSecurity}?ReturnUrl=${encodeURIComponent(pathname + search)}`

  const [open, setOpen] = useState(false)
  const root = useRef<HTMLDivElement>(null)
  const toggle = useRef<HTMLButtonElement>(null)
  const menuId = useId()

  // Clic ou focus à l'extérieur : le menu se ferme (sans reprendre le focus)
  useEffect(() => {
    if (!open) return
    const outside = (event: Event) => {
      if (!root.current?.contains(event.target as Node)) setOpen(false)
    }
    document.addEventListener('pointerdown', outside)
    document.addEventListener('focusin', outside)
    return () => {
      document.removeEventListener('pointerdown', outside)
      document.removeEventListener('focusin', outside)
    }
  }, [open])

  const items = () => [...(root.current?.querySelectorAll<HTMLElement>('.dropdown-item') ?? [])]
  const moveFocus = (step: number) => {
    const list = items()
    const index = list.indexOf(document.activeElement as HTMLElement)
    list[(index + step + list.length) % list.length]?.focus()
  }

  const onKeyDown = (event: KeyboardEvent) => {
    if (event.key === 'Escape' && open) {
      event.preventDefault()
      setOpen(false)
      toggle.current?.focus()
    } else if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
      event.preventDefault()
      const step = event.key === 'ArrowDown' ? 1 : -1
      if (!open) {
        setOpen(true)
        // Le menu s'affiche au prochain rendu : on y place alors le focus
        requestAnimationFrame(() => (step > 0 ? items()[0] : items().at(-1))?.focus())
      } else {
        moveFocus(step)
      }
    }
  }

  /** Lien vers un écran React : navigation sans rechargement, puis le menu se ferme. */
  const go = (url: string) => (event: MouseEvent<HTMLAnchorElement>) => {
    followLink(event, url)
    if (event.defaultPrevented) setOpen(false)
  }

  const name = access?.displayName ?? ''
  const initial = name ? name[0].toUpperCase() : '?'
  // Comme Razor : les liens de l'espace usager seulement hors de l'administration et pour un compte qui y a droit
  const userLinks = !adminSpace && access?.hasUserSpace !== false
  // Assistance (issue #109) : réponses du support non lues, dans l'espace usager seulement
  const unread = useSupportUnread(userLinks && access?.hasUserSpace === true)
  const switchTo = access?.canAccessAdministration && access.hasUserSpace
    ? (adminSpace ? { href: appRoutes.dashboard, label: 'Switch to user space' as const } : { href: appRoutes.admin, label: 'Switch to administration' as const })
    : null

  return (
    <div className="dropdown" ref={root} onKeyDown={onKeyDown}>
      <button ref={toggle} className={`btn st-user-toggle dropdown-toggle${open ? ' show' : ''}`} type="button"
              aria-expanded={open} aria-controls={menuId}
              aria-label={[name, t('Account menu'), unread > 0 ? t('New support reply') : ''].filter(Boolean).join(', ')}
              onClick={() => setOpen((value) => !value)}>
        <span className="st-avatar st-avatar--initial" aria-hidden="true">{initial}{unread > 0 && <span className="st-avatar__dot" />}</span>
        {name && <span className="st-user-name d-none d-sm-inline-block fw-semibold">{name}</span>}
      </button>
      {/* data-bs-popper : positionnement statique de Bootstrap (aligné à droite, sous le bouton) sans Popper */}
      <ul id={menuId} className={`dropdown-menu dropdown-menu-end st-dropdown st-dropdown--animated${open ? ' show' : ''}`} data-bs-popper="static" aria-hidden={!open}>
        {/* Rappel du nom : il est masqué dans la barre quand la place manque */}
        {name && <li><span className="dropdown-header text-truncate">{name}</span></li>}
        {userLinks ? (
          <>
            <li><a className="dropdown-item" href={appRoutes.writerApplication} onClick={go(appRoutes.writerApplication)}>{t('Become a writer')}</a></li>
            {access?.isWriter && <li><a className="dropdown-item" href={appRoutes.writerArticles} onClick={go(appRoutes.writerArticles)}>{t('My articles')}</a></li>}
            <li><a className="dropdown-item" href={appRoutes.profile} onClick={go(appRoutes.profile)}>{t('My profile')}</a></li>
            <li>
              <a className="dropdown-item st-dropdown__support" href={appRoutes.accountSupport} onClick={go(appRoutes.accountSupport)}>
                {t('Support')}
                {unread > 0 && <span className="st-count">{unread}<span className="visually-hidden"> {t('unread replies')}</span></span>}
              </a>
            </li>
          </>
        ) : (
          <li><a className="dropdown-item" href={securityHref}>{t('Account security')}</a></li>
        )}
        {switchTo && <li><a className="dropdown-item" href={switchTo.href} onClick={go(switchTo.href)}>{t(switchTo.label)}</a></li>}
        <li><hr className="dropdown-divider" /></li>
        <li>
          <button type="button" className="dropdown-item st-dropdown__danger" onClick={() => { void signOut() }}>
            {t('Log out')}
          </button>
        </li>
      </ul>
    </div>
  )
}
