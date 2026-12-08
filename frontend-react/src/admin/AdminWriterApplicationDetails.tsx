import AdminNotice from './AdminNotice'
import { useEffect, useRef, useState, type FormEvent } from 'react'
import { ApiError } from '../api/apiFetch'
import { applicationStatuses, decideApplication, getApplication, getApplicationCv, type ApplicationDetails } from '../api/adminWriterApplications'
import { CharacterCount } from '../forms/CharacterCount'
import { counterId } from '../forms/formUtils'
import { useI18n } from '../i18n/context'
import { messages, type MessageKey } from '../i18n/messages'
import { adminWriterApplicationIdOf, adminWriterApplicationsReturn, appRoutes, followLink, navigate, useLocation } from '../router'
import { usePageStyles } from '../usePageStyles'
import { DelayedLoading } from './adminLoading'
import css from '../../../backend-dotnet/sleeptracker/sleeptracker/wwwroot/css/pages/writer-applications.css?inline'

export default function AdminWriterApplicationDetails({ accept = false }: { accept?: boolean }) {
  usePageStyles(css)
  const { t, lang } = useI18n()
  const { pathname, search } = useLocation()
  const id = adminWriterApplicationIdOf(pathname)!
  const back = adminWriterApplicationsReturn(search)
  const suffix = '?returnTo=' + encodeURIComponent(back)
  const detailUrl = appRoutes.adminWriterApplication(id) + suffix
  const acceptUrl = appRoutes.adminWriterApplication(id, true) + suffix
  const [data, setData] = useState<ApplicationDetails | null>(null)
  const [reason, setReason] = useState('')
  const [error, setError] = useState('')
  const [fields, setFields] = useState<Record<string, string[]>>({})
  const [busy, setBusy] = useState(false)
  const [downloading, setDownloading] = useState(false)
  const [reload, setReload] = useState(0)
  const summary = useRef<HTMLDivElement>(null)
  useEffect(() => {
    let active = true
    getApplication(id, lang).then(result => {
      if (!active) return
      if (accept && (result.self || result.application.status !== 0)) { navigate(detailUrl, { replace: true }); return }
      setData(result); setError('')
    }).catch((e: unknown) => { if (active) { setData(null); setError(e instanceof ApiError ? e.message : t('The server could not be reached. Check your connection, then try again.')) } })
    return () => { active = false }
  }, [id, lang, t, accept, detailUrl, reload])
  useEffect(() => { if (error || Object.keys(fields).length) summary.current?.focus() }, [error, fields])
  const localized = (message: string) => {
    const key = (Object.keys(messages.en) as MessageKey[]).find(k => k === message || Object.values(messages).some(dictionary => dictionary[k] === message))
    return key ? t(key) : message
  }
  const decide = async (event: FormEvent) => {
    event.preventDefault()
    if (busy || !data || data.self || data.application.status !== 0) return
    setFields({}); setError('')
    if (!accept && (!reason.trim() || reason.trim().length > 2000)) { setFields({ reason: [t('Give a rejection reason of 1 to 2000 characters.')] }); return }
    setBusy(true)
    try {
      await decideApplication(id, accept, reason, lang)
      // Saved et AlreadyDecided relisent tous deux la décision enregistrée, sans prétendre avoir remplacé celle d'un collègue.
      if (accept) navigate(detailUrl)
      else { setData(await getApplication(id, lang)); setReason('') }
    } catch (e) {
      setError(e instanceof ApiError ? e.message : t('The server could not be reached. Check your connection, then try again.'))
      if (e instanceof ApiError) setFields(e.fieldErrors)
    } finally { setBusy(false) }
  }
  const download = async () => {
    if (downloading) return
    setDownloading(true); setError('')
    try {
      const blob = await getApplicationCv(id, lang)
      const url = URL.createObjectURL(blob)
      const link = document.createElement('a')
      link.href = url; link.download = `candidature-${id}-cv.pdf`
      document.body.append(link); link.click(); link.remove()
      // Laisser le navigateur démarrer le téléchargement avant de libérer la référence au document privé.
      window.setTimeout(() => URL.revokeObjectURL(url), 1000)
    } catch (e) { setError(e instanceof ApiError ? e.message : t('The server could not be reached. Check your connection, then try again.')) }
    finally { setDownloading(false) }
  }
  const application = data?.application
  return <div className="st-writer">
    <header className="st-admin__head"><h1 className="st-admin__title">{t(accept ? 'Accept application' : 'Review application')}</h1>
      {application && !accept && <><p className="st-writer__slug">{application.email}</p><p className="st-writer__meta">{t('Application no. {0} from this account', application.rank)}</p></>}
    </header>
    {(error || Object.keys(fields).length > 0) && <div className="st-writer__notice" role="alert" ref={summary} tabIndex={-1}>
      {error && <p>{localized(error)}</p>}<ul>{Object.entries(fields).flatMap(([field, values]) => values.map(value => <li key={field + value}>{field === 'reason' ? <a href="#writer-reason">{localized(value)}</a> : localized(value)}</li>))}</ul>
      {error && <button className="btn btn-st-ghost" disabled={busy} onClick={() => setReload(n => n + 1)}>{t('Try again')}</button>}
    </div>}
    <DelayedLoading active={!data && !error} className="" />
    {application && (accept ? <section className="st-writer__panel" aria-labelledby="accept-applicant">
      <h2 className="st-writer__heading" id="accept-applicant">{application.email}</h2><p>{t('This account will receive the writer role and will have to sign in again. The private CV will be deleted. This decision cannot be changed here.')}</p>
      <form className="st-writer__actions" onSubmit={e => { void decide(e) }}><button className="btn btn-st" disabled={busy}>{t('Confirm acceptance')}</button><a className="btn btn-st-ghost" href={detailUrl} onClick={e => followLink(e, detailUrl)}>{t('Cancel')}</a></form>
    </section> : <>
      <section className="st-writer__panel mb-4" aria-labelledby="motivation-title"><h2 className="st-writer__heading" id="motivation-title">{t('Motivation')}</h2><p className="st-writer__text">{application.motivation}</p><p><strong>{t(applicationStatuses[application.status])}</strong></p>
        {application.status === 0 ? <button className="btn btn-st-ghost" disabled={downloading || busy} onClick={() => { void download() }}>{t('Download private CV')}</button> : <AdminNotice text={t("The decision has been recorded and the applicant's CV has been deleted.")} tone={application.status === 1 ? 'success' : 'danger'} />}
        {application.rejectionReason && <><h3 className="st-writer__heading">{t('Rejection reason')}</h3><p className="st-writer__text">{application.rejectionReason}</p></>}
      </section>
      {application.status === 0 && (data.self ? <p className="st-writer__notice">{t('Another administrator must review your application.')}</p> : <section className="st-writer__panel mb-4" aria-labelledby="decision-title"><h2 className="st-writer__heading" id="decision-title">{t('Decision')}</h2>
        <p>{t('Accepting grants the writer role. Either decision deletes the CV and cannot be changed here.')}</p>
        <p className="mb-4"><a className="btn btn-st" href={acceptUrl} onClick={e => followLink(e, acceptUrl)}>{t('Accept application')}</a></p>
        <form noValidate onSubmit={e => { void decide(e) }}><label className="form-label" htmlFor="writer-reason">{t('Rejection reason')}</label><textarea className="form-control" id="writer-reason" rows={4} maxLength={2000} required value={reason} disabled={busy} onChange={e => setReason(e.target.value)} aria-describedby={`reason-help reason-error ${counterId('writer-reason')}`} aria-invalid={!!fields.reason} />
          <p className="st-writer__help" id="reason-help">{t('Required when rejecting, up to 2000 characters. The applicant will see this reason.')}</p><span className="st-writer__error" id="reason-error">{fields.reason?.map(localized).join(' ')}</span>
          <CharacterCount fieldId="writer-reason" length={reason.length} max={2000} />
          <button className="btn btn-st-ghost mt-3" disabled={busy || downloading}>{t('Reject application')}</button>
        </form>
      </section>)}
      <a className="btn btn-st-ghost" href={back} onClick={e => followLink(e, back)}>{t('Back to applications')}</a>
    </>)}
    {!data && error && <a className="btn btn-st-ghost" href={back} onClick={e => followLink(e, back)}>{t('Back to applications')}</a>}
  </div>
}
