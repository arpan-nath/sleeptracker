import AdminNotice from './AdminNotice'
// Fiche et confirmations : mêmes services et styles que les vues AdminUsers Razor.
import { useEffect, useRef, useState } from 'react'
import { ApiError } from '../api/apiFetch'
import { changeUserRole, changeUserStatus, getAdminUser, prepareUserRole, type ChangeResult, type RoleAction, type RoleConfirmation, type UserDetail } from '../api/adminUsers'
import { useI18n } from '../i18n/context'
import type { MessageKey } from '../i18n/messages'
import { appRoutes, adminUserIdOf, adminUsersReturn, followLink, useLocation } from '../router'
import { usePageStyles } from '../usePageStyles'
import { useAccountAccess } from '../shell/accountAccess'
import { count, shortDateTime, signed } from './format'
import AuditTable from './AuditTable'
import { DelayedLoading } from './adminLoading'
import css from '../../../backend-dotnet/sleeptracker/sleeptracker/wwwroot/css/pages/admin-users.css?inline'
import auditCss from '../../../backend-dotnet/sleeptracker/sleeptracker/wwwroot/css/pages/admin-audit.css?inline'

export default function AdminUserDetails() {
  usePageStyles(css + auditCss)
  const { t, lang } = useI18n()
  const { pathname, search } = useLocation()
  const id = adminUserIdOf(pathname)!
  const back = adminUsersReturn(search)
  const access = useAccountAccess()
  const [data, setData] = useState<UserDetail | null>(null)
  const [reload, setReload] = useState(0)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [forbidden, setForbidden] = useState(false)
  const [notice, setNotice] = useState('')
  const [noticeTone, setNoticeTone] = useState<'success' | 'warning'>('success')
  const [confirmation, setConfirmation] = useState<RoleConfirmation | 'suspend' | null>(null)
  const confirmRef = useRef<HTMLElement>(null)
  const errorRef = useRef<HTMLDivElement>(null)
  useEffect(() => {
    let active = true
    getAdminUser(id).then(d => { if (active) { setData(d); setError(''); setForbidden(false) } }).catch((e: unknown) => {
      if (!active) return
      setData(null)
      if (e instanceof ApiError && e.status === 403) { setForbidden(true); setError('') }
      else setError(e instanceof ApiError ? e.message : t('The server could not be reached. Check your connection, then try again.'))
    })
    return () => { active = false }
  }, [id, reload, lang, t])
  useEffect(() => { if (confirmation) confirmRef.current?.focus() }, [confirmation])
  useEffect(() => { if (error) errorRef.current?.focus() }, [error])
  const perform = async (operation: () => Promise<ChangeResult>, tone: 'success' | 'warning' = 'success') => {
    if (busy) return
    setBusy(true); setError(''); setNotice('')
    try {
      const result = await operation()
      setConfirmation(null)
      // Reprendre l'authentification pour renouveler les rôles du JWT et les droits de navigation.
      if (result.reauthenticate) { window.location.reload(); return }
      setNoticeTone(tone); setNotice(result.message); setReload(n => n + 1)
    } catch (e) {
      setError(e instanceof ApiError ? e.message : t('The server could not be reached. Check your connection, then try again.'))
      // Une confirmation périmée doit être préparée et relue de nouveau.
      setConfirmation(null)
    } finally { setBusy(false) }
  }
  const roleChange = async (action: RoleAction) => {
    if (!data || busy) return
    if (!data.self && !(action.assigned && data.privilegedRoles.includes(action.role))) {
      await perform(() => changeUserRole(id, action), 'warning'); return
    }
    setBusy(true); setError('')
    try { setConfirmation(await prepareUserRole(id, action)) }
    catch (e) { setError(e instanceof ApiError ? e.message : t('The server could not be reached. Check your connection, then try again.')) }
    finally { setBusy(false) }
  }
  const roleLabel = (role: string) => t(role as MessageKey)
  const statuses: MessageKey[] = ['Active', 'Suspended', 'Deactivated']
  const txTypes: MessageKey[] = ['Welcome credits', 'Purchase', 'Report', 'Referral reward']
  const date = (value: string) => <time dateTime={value}>{shortDateTime(lang, value)} {t('UTC')}</time>
  const roles = data ? [...data.user.roles.filter(r => !data.editableRoles.includes(r)), ...data.editableRoles.slice().sort((a, b) => Number(data.user.roles.includes(b)) - Number(data.user.roles.includes(a)))] : []
  return <div className="st-user-admin">
    <a className="st-admin__back" href={back} onClick={e => followLink(e, back)}>
      <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d="M19 12H5m6 6-6-6 6-6" /></svg>
      <span>{t(back.startsWith(appRoutes.adminAudit) ? 'Audit log' : 'Back to users')}</span>
    </a>
    <header className="st-admin__head"><h1 className="st-admin__title">{data?.user.email ?? t('Manage account')}</h1></header>
    {forbidden ? <section className="st-admin__card st-admin__section" role="alert">
      <p className="mb-3">{t('You do not have access to this administration section.')}</p>
      <a className="btn btn-st-ghost" href={appRoutes.admin} onClick={e => followLink(e, appRoutes.admin)}>{t('Back to overview')}</a>
    </section> : <>
    {error && <div className="st-user-admin__notice st-user-admin__notice--error" role="alert" ref={errorRef} tabIndex={-1}><p>{error}</p><button className="btn btn-st-ghost" disabled={busy} onClick={() => setReload(n => n + 1)}>{t('Try again')}</button></div>}
    <AdminNotice text={notice} tone={noticeTone} occurrence={`${id}:${reload}`} />
    <DelayedLoading active={!data && !error} />
    {confirmation && <section className="st-admin__card st-admin__section mb-4" ref={confirmRef} tabIndex={-1} aria-labelledby="confirm-user">
      <h2 className="st-admin__h2" id="confirm-user">{confirmation === 'suspend' ? t('Suspend account') : t(confirmation.assigned ? 'Assign the {0} role?' : 'Remove the {0} role?', roleLabel(confirmation.role))}</h2>
      {confirmation === 'suspend' ? <p>{t('This account will no longer be able to sign in. Existing access will be refused on the next protected request. You can reactivate it later.')}</p> : <>
        {confirmation.self ? <p>{t('Your other browser sessions will end. This session will stay signed in.')}</p> : <><p>{t('The account {0} will receive this administrator role.', confirmation.user.email)}</p><p>{t(confirmation.role === 'SuperAdmin' ? 'It will be able to manage every administration area and every administrator role, including Super administrator.' : 'It will be able to manage accounts and assign or remove the specialized administrator roles.')}</p>
        {confirmation.user.roles.some(r => r === 'User' || r === 'Redacteur') && <p>{t('It will keep access to the user space (sleep tracking, reports, credits).')}</p>}
        <p>{t('Its open sessions will end and it must sign in again.')}</p></>}
        <p>{t('The change is recorded.')}</p>
      </>}
      <div className="d-flex flex-wrap gap-2"><button className="btn btn-st" disabled={busy} onClick={() => { void perform(() => confirmation === 'suspend' ? changeUserStatus(id, true) : changeUserRole(id, { role: confirmation.role, assigned: confirmation.assigned, confirmation: confirmation.token }), 'warning') }}>{confirmation === 'suspend' ? t('Confirm suspension') : t(confirmation.assigned ? 'Assign {0}' : 'Remove {0}', roleLabel(confirmation.role))}</button><button className="btn btn-st-ghost" disabled={busy} onClick={() => setConfirmation(null)}>{t('Cancel')}</button></div>
    </section>}
    {data && <>
      <section className="st-admin__card"><div className="st-admin__section"><h2 className="st-admin__h2">{t('Account status')}</h2><div className="st-admin__statusrow"><span className={`st-chip ${data.user.status === 0 ? 'st-chip--ok' : 'st-chip--danger'}`}><span className="st-chip__dot" aria-hidden="true" />{t(statuses[data.user.status])}</span>
        {data.canChangeStatus && <button className={`btn ${data.user.status === 0 ? 'btn-st-danger-ghost' : 'btn-st-ghost'}`} disabled={busy || !!confirmation} onClick={() => data.user.status === 0 ? setConfirmation('suspend') : void perform(() => changeUserStatus(id, false))}>{t(data.user.status === 0 ? 'Suspend account' : 'Reactivate account')}</button>}
      </div>{!data.canChangeStatus && <p className="st-admin__note">{t('You cannot change this account status.')}</p>}</div>
      <div className="st-admin__section"><h2 className="st-admin__h2">{t('Roles')}</h2>
        {!!data.editableRoles.length && !data.self && <p className="st-admin__note">{t('Role changes end existing browser sessions. The user must sign in again.')}</p>}
        <ul className="st-admin__roles">{roles.map(role => {
          const assigned = data.user.roles.includes(role)
          const confirm = data.self || (!assigned && data.privilegedRoles.includes(role))
          return <li className="st-admin__role" key={role}><span className="st-admin__role-name">{roleLabel(role)} {assigned && <span className="st-chip st-chip--pending">{t('Assigned')}</span>}{confirm && !data.self && <span className="st-admin__lock">{t('Confirmation required')}</span>}</span>
            {data.editableRoles.includes(role) && <button className="btn btn-st-ghost" disabled={busy || !!confirmation} aria-label={t(assigned ? 'Remove role {0}' : 'Assign role {0}', roleLabel(role))} onClick={() => { void roleChange({ role, assigned: !assigned }) }}>{t(assigned ? 'Remove' : 'Assign')}{confirm ? '…' : ''}</button>}
          </li>
        })}</ul>
        {!roles.length && <span className="st-admin__sub">{t('No roles')}</span>}
        {!data.editableRoles.length && <p className="st-admin__note">{t("You cannot change this account's roles.")}</p>}
      </div></section>
      <section className="st-admin__section-block"><div className="st-admin__card"><div className="st-admin__section st-admin__section-head"><h2 className="st-admin__h2">{t('Credits')}</h2><div className="st-admin__kv"><span>{t('Current balance')}</span><strong className="st-user-admin__number">{count(lang, data.creditBalance)}</strong></div></div>
      {!data.recentCreditTransactions.length ? <p className="st-admin__section st-admin__note">{t('No credit transactions recorded for this account.')}</p> : <table className="st-admin__table" role="table"><thead role="rowgroup"><tr role="row">{(['Date (UTC)', 'Type', 'Change', 'Balance'] as MessageKey[]).map(k => <th scope="col" key={k}>{t(k)}</th>)}</tr></thead><tbody role="rowgroup">{data.recentCreditTransactions.map(tx => <tr role="row" key={tx.id}><td role="cell"><span className="st-admin__mlabel">{t('Date (UTC)')}: </span>{date(tx.createdAt)}</td><td role="cell">{t(txTypes[tx.type] ?? 'Other transaction')}</td><td role="cell" className="st-admin__num"><span className="st-admin__mlabel">{t('Change')}: </span>{signed(lang, tx.amount)}</td><td role="cell" className="st-admin__num"><span className="st-admin__mlabel">{t('Balance')}: </span>{count(lang, tx.balance)}</td></tr>)}</tbody></table>}</div></section>
      <section className="st-admin__section-block"><div className="st-admin__card"><div className="st-admin__section st-admin__section-head"><h2 className="st-admin__h2">{t('Reports')}</h2><div className="st-admin__kv"><span>{t('Generated reports')}</span><strong className="st-user-admin__number">{count(lang, data.reportCount)}</strong></div></div>
      {!data.recentReports.length ? <p className="st-admin__section st-admin__note">{t('No reports generated for this account.')}</p> : <table className="st-admin__table" role="table"><thead role="rowgroup"><tr role="row"><th scope="col">{t('Period covered')}</th><th scope="col">{t('Generated on (UTC)')}</th></tr></thead><tbody role="rowgroup">{data.recentReports.map(r => <tr role="row" key={r.id}><td role="cell"><span className="st-admin__mlabel">{t('Period covered')}: </span>{r.dateRangeStart.slice(0, 10)} — {r.dateRangeEnd.slice(0, 10)}</td><td role="cell"><span className="st-admin__mlabel">{t('Generated on (UTC)')}: </span>{date(r.createdAt)}</td></tr>)}</tbody></table>}</div></section>
      {access?.administration?.audit && <section className="st-admin__section-block"><div className="st-admin__card"><div className="st-admin__section st-admin__section-head"><h2 className="st-admin__h2">{t('Audit history')}</h2><a className="btn btn-st-ghost" href={appRoutes.adminAudit + '?search=' + encodeURIComponent(data.user.email)} onClick={e => followLink(e, appRoutes.adminAudit + '?search=' + encodeURIComponent(data.user.email))}>{t('View all in audit log')}</a></div>{data.recentAudit.length ? <AuditTable entries={data.recentAudit} forAccount /> : <p className="st-admin__section st-admin__note">{t('No audit events recorded for this account.')}</p>}</div></section>}
    </>}
    </>}
  </div>
}
