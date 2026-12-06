// src/shell/UserMenu.tsx — menu du compte du client React (issue #86), comme celui de _Header.cshtml (espace membre) :
// nom, « Devenir rédacteur », « Mes articles » (rédacteurs), « Mon profil », « Passer à l'administration » (si le compte
// y a droit), « Se déconnecter ». « Mes articles », le profil et les réglages du compte sont des écrans React.
// Menu déroulant sans Bootstrap JS : mêmes classes que le MVC (dropdown-menu.show pour l'ouvrir), Échap et clic à
// l'extérieur ferment, flèches haut / bas parcourent les liens.
import { useEffect, useId, useRef, useState, type KeyboardEvent } from 'react'
import { apiFetch } from '../api/apiFetch'
import { signOut } from '../auth/auth'
import { backendRoutes } from '../dashboard/routes'
import { useI18n } from '../i18n/context'
import { appRoutes, followLink } from '../router'

type Access = { canAccessAdministration: boolean; displayName: string; isWriter: boolean }

export default function UserMenu() {
  const { t } = useI18n()
  // Droits inconnus (chargement, échec) : ni « Mes articles » ni l'administration ; le serveur reste la source de vérité
  const [access, setAccess] = useState<Access | null>(null)
  useEffect(() => {
    let active = true
    apiFetch<Access>('/api/account/access')
      .then((result) => { if (active) setAccess(result) })
      .catch(() => { /* Menu réduit au profil et à la déconnexion */ })
    return () => { active = false }
  }, [])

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

  const name = access?.displayName ?? ''
  const initial = name ? name[0].toUpperCase() : '?'

  return (
    <div className="dropdown" ref={root} onKeyDown={onKeyDown}>
      <button ref={toggle} className={`btn st-user-toggle dropdown-toggle${open ? ' show' : ''}`} type="button"
              aria-expanded={open} aria-controls={menuId}
              aria-label={name ? `${name}, ${t('Account menu')}` : t('Account menu')}
              onClick={() => setOpen((value) => !value)}>
        <span className="st-avatar st-avatar--initial" aria-hidden="true">{initial}</span>
        {name && <span className="st-user-name d-none d-sm-inline-block fw-semibold">{name}</span>}
      </button>
      {/* data-bs-popper : positionnement statique de Bootstrap (aligné à droite, sous le bouton) sans Popper */}
      <ul id={menuId} className={`dropdown-menu dropdown-menu-end st-dropdown${open ? ' show' : ''}`} data-bs-popper="static">
        {/* Rappel du nom : il est masqué dans la barre quand la place manque */}
        {name && <li><span className="dropdown-header text-truncate">{name}</span></li>}
        <li><a className="dropdown-item" href={appRoutes.writerApplication} onClick={(event) => { followLink(event, appRoutes.writerApplication); if (event.defaultPrevented) setOpen(false) }}>{t('Become a writer')}</a></li>
        {access?.isWriter && <li><a className="dropdown-item" href={appRoutes.writerArticles} onClick={(event) => { followLink(event, appRoutes.writerArticles); if (event.defaultPrevented) setOpen(false) }}>{t('My articles')}</a></li>}
        <li><a className="dropdown-item" href={appRoutes.profile} onClick={(event) => { followLink(event, appRoutes.profile); if (event.defaultPrevented) setOpen(false) }}>{t('My profile')}</a></li>
        {access?.canAccessAdministration && (
          <li><a className="dropdown-item" href={backendRoutes.admin}>{t('Switch to administration')}</a></li>
        )}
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
