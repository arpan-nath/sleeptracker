// src/admin/AuditTable.tsx — tableau d'activité d'audit de l'accueil de l'administration, comme Views/Admin/Index.cshtml :
// date UTC, action, catégorie (pastille), auteur et compte touché (liens vers le détail du compte), détails.
import { appRoutes, followLink } from '../router'
import type { MessageKey } from '../i18n/messages'
import type { AuditEntry } from '../api/admin'
import { useI18n } from '../i18n/context'
import { shortDateTime } from './format'

// Couleur de la pastille selon la catégorie, comme CategoryChip dans la vue Razor
const chip = (category: string) =>
  category === 'UserManagement' ? 'st-chip--ok' : category === 'AdminManagement' ? 'st-chip--pending' : 'st-chip--outline'

// Point de coupure après l'arobase et avant les points du domaine : évite les coupures au milieu d'un mot
const breakable = (email: string) => {
  const at = email.indexOf('@')
  if (at < 0) return email
  const domainParts = email.slice(at + 1).split('.')
  return (
    <>
      {email.slice(0, at + 1)}
      <wbr />
      {domainParts.map((part, i) => i === 0 ? part : <span key={i}><wbr />.{part}</span>)}
    </>
  )
}

// forAccount : historique d'un compte (fiche AdminUsers/Details) — sans la colonne « Compte concerné », qui serait ce compte
export default function AuditTable({ entries, full = false, returnTo, forAccount = false }: { entries: AuditEntry[]; full?: boolean; returnTo?: string; forAccount?: boolean }) {
  const { t, lang } = useI18n()
  const userDetailsHref = (id: string) => appRoutes.adminUser(id) + (returnTo ? '?returnTo=' + encodeURIComponent(returnTo) : '')
  const person = (id: string | null, email: string | null, deletedAccount: boolean, fallback: 'System' | '—') => {
    if (id && email) return <a className="st-audit__link" href={userDetailsHref(id)} onClick={e => followLink(e, userDetailsHref(id))}>{breakable(email)}</a>
    if (deletedAccount) return <span className="st-admin__sub">{t('Deleted account')}</span>
    return <span className="st-admin__sub">{fallback === 'System' ? t('System') : '—'}</span>
  }
  return (
    <table className={forAccount ? "st-admin__table st-audit__table st-audit__table--account" : "st-admin__table st-audit__table"} role="table">
      <thead role="rowgroup"><tr role="row">
        <th role="columnheader" scope="col">{t('Date (UTC)')}</th>
        <th role="columnheader" scope="col">{t('Action')}</th>
        {full && <th role="columnheader" scope="col">{t('Event type')}</th>}
        <th role="columnheader" scope="col">{t('Category')}</th>
        <th role="columnheader" scope="col">{t('Performed by')}</th>
        {!forAccount && <th role="columnheader" scope="col">{t('Affected user')}</th>}
        <th role="columnheader" scope="col">{t('Details')}</th>
      </tr></thead>
      <tbody role="rowgroup">
        {entries.map((entry) => (
          <tr role="row" key={entry.id}>
            <td role="cell"><span className="st-admin__mlabel">{t('Date (UTC)')}: </span><time dateTime={entry.createdAt}>{shortDateTime(lang, entry.createdAt)} {t('UTC')}</time></td>
            <td role="cell"><span className="st-admin__name">{entry.actionLabel}</span></td>
            {full && <td role="cell"><span className="st-admin__mlabel">{t('Event type')}: </span><span className={`st-chip st-audit__importance st-audit__importance--${entry.importance}`}>{t(('AuditImportance.' + entry.importance) as MessageKey)}</span></td>}
            <td role="cell"><span className="visually-hidden">{t('Category')}: </span><span className={`st-chip ${full ? 'st-chip--outline' : chip(entry.category)}`}>{!full && <span className="st-chip__dot" aria-hidden="true" />}{entry.categoryLabel}</span></td>
            <td role="cell"><span className="st-admin__mlabel">{t('Performed by')}: </span>{person(entry.performedByUserId, entry.performedByEmail, entry.deletedAccount, 'System')}</td>
            {!forAccount && <td role="cell"><span className="st-admin__mlabel">{t('Affected user')}: </span>{person(entry.affectedUserId, entry.affectedUserEmail, entry.deletedAccount, '—')}</td>}
            <td role="cell"><span className="st-admin__mlabel">{t('Details')}: </span><span className="st-audit__details">{entry.details}</span></td>
          </tr>
        ))}
      </tbody>
    </table>
  )
}
