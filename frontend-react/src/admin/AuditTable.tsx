// src/admin/AuditTable.tsx — tableau d'activité d'audit de l'accueil de l'administration, comme Views/Admin/Index.cshtml :
// date UTC, action, catégorie (pastille), auteur et compte touché (liens vers le détail du compte), détails.
import type { AuditEntry } from '../api/admin'
import { useI18n } from '../i18n/context'
import { shortDateTime } from './format'

// Couleur de la pastille selon la catégorie, comme CategoryChip dans la vue Razor
const chip = (category: string) =>
  category === 'UserManagement' ? 'st-chip--ok' : category === 'AdminManagement' ? 'st-chip--pending' : 'st-chip--outline'

/** Détail d'un compte : page Razor tant que la gestion des comptes n'a pas d'écran React. */
export const userDetailsHref = (id: string) => `/AdminUsers/Details/${encodeURIComponent(id)}`

export default function AuditTable({ entries }: { entries: AuditEntry[] }) {
  const { t, lang } = useI18n()
  const person = (id: string | null, email: string | null, deletedAccount: boolean, fallback: 'System' | '—') => {
    if (id && email) return <a className="st-audit__link" href={userDetailsHref(id)}>{email}</a>
    if (deletedAccount) return <span className="st-admin__sub">{t('Deleted account')}</span>
    return <span className="st-admin__sub">{fallback === 'System' ? t('System') : '—'}</span>
  }
  return (
    <table className="st-admin__table st-audit__table" role="table">
      <thead role="rowgroup"><tr role="row">
        <th role="columnheader" scope="col">{t('Date (UTC)')}</th>
        <th role="columnheader" scope="col">{t('Action')}</th>
        <th role="columnheader" scope="col">{t('Category')}</th>
        <th role="columnheader" scope="col">{t('Performed by')}</th>
        <th role="columnheader" scope="col">{t('Affected user')}</th>
        <th role="columnheader" scope="col">{t('Details')}</th>
      </tr></thead>
      <tbody role="rowgroup">
        {entries.map((entry) => (
          <tr role="row" key={entry.id}>
            <td role="cell"><span className="st-admin__mlabel">{t('Date (UTC)')}: </span><time dateTime={entry.createdAt}>{shortDateTime(lang, entry.createdAt)} {t('UTC')}</time></td>
            <td role="cell"><span className="st-admin__name">{entry.actionLabel}</span></td>
            <td role="cell"><span className="visually-hidden">{t('Category')}: </span><span className={`st-chip ${chip(entry.category)}`}><span className="st-chip__dot" aria-hidden="true" />{entry.categoryLabel}</span></td>
            <td role="cell"><span className="st-admin__mlabel">{t('Performed by')}: </span>{person(entry.performedByUserId, entry.performedByEmail, entry.deletedAccount, 'System')}</td>
            <td role="cell"><span className="st-admin__mlabel">{t('Affected user')}: </span>{person(entry.affectedUserId, entry.affectedUserEmail, entry.deletedAccount, '—')}</td>
            <td role="cell"><span className="st-admin__mlabel">{t('Details')}: </span><span className="st-audit__details">{entry.details}</span></td>
          </tr>
        ))}
      </tbody>
    </table>
  )
}
