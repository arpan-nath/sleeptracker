// src/admin/AdminSupport.tsx — file du support (issue #109), comme Views/AdminSupport/Index.cshtml : onglets par statut
// avec leur nombre, demandes ouvertes les plus anciennes d'abord.
import { useCallback, useEffect, useState } from 'react'
import { ApiError } from '../api/apiFetch'
import { getSupportQueue, supportStatuses, type SupportQueue, type SupportStatus } from '../api/support'
import { useI18n } from '../i18n/context'
import type { MessageKey } from '../i18n/messages'
import { statusKey, topicKey, useSupportStyles, utcDateTime } from '../profile/supportCommon'
import { appRoutes, followLink, useLocation } from '../router'
import { refreshSupportOpen, useSupportQueueUpdates } from '../shell/supportQueue'
import { DelayedLoading } from './adminLoading'

const emptyText: Record<SupportStatus, MessageKey> = {
  Open: 'No open requests. Every user has an answer.',
  AwaitingUser: 'No requests awaiting a user.',
  Resolved: 'No resolved requests yet.',
}

export default function AdminSupport() {
  useSupportStyles()
  const { t, lang } = useI18n()
  const { search } = useLocation()
  const params = new URLSearchParams(search)
  const requested = params.get('status') as SupportStatus | null
  const status: SupportStatus = requested && supportStatuses.includes(requested) ? requested : 'Open'
  const page = Math.max(1, Number(params.get('page')) || 1)
  const [data, setData] = useState<SupportQueue | null>(null)
  const [failed, setFailed] = useState<'forbidden' | 'network' | false>(false)
  const [reload, setReload] = useState(0)

  useEffect(() => {
    let active = true
    getSupportQueue(status, page)
      .then((result) => { if (active) { setData(result); setFailed(false) } })
      .catch((error: unknown) => { if (active) setFailed(error instanceof ApiError && error.status === 403 ? 'forbidden' : 'network') })
    return () => { active = false }
  }, [status, page, reload])
  const retry = () => { setFailed(false); setReload((n) => n + 1) }
  // Nouvelle demande ou réponse pendant la lecture : annonce et bouton, la liste n'est jamais rechargée d'office
  // (le focus clavier resterait sur une ligne qui disparaît)
  const [changed, setChanged] = useState(false)
  useSupportQueueUpdates(useCallback(() => setChanged(true), []))
  const refresh = () => { setChanged(false); refreshSupportOpen(); setReload((n) => n + 1) }

  const listUrl = (s: SupportStatus, n = 1) => `${appRoutes.adminSupport(s)}${n > 1 ? `&page=${n}` : ''}`
  const returnTo = listUrl(status, page)
  const counts: Record<SupportStatus, number> = { Open: data?.openCount ?? 0, AwaitingUser: data?.awaitingUserCount ?? 0, Resolved: data?.resolvedCount ?? 0 }
  const when: MessageKey = status === 'Open' ? 'Waiting since' : 'Updated'
  const current = data?.status === status ? data : null

  return (
    <div className="st-support">
      <header className="st-admin__head">
        <h1 className="st-admin__title">{t('Support')}</h1>
        <p className="st-admin__intro">{t('Read user requests and reply in their conversation. Open requests waiting the longest appear first.')}</p>
      </header>
      <section className="st-admin__card" aria-labelledby="st-support-list-title">
        <h2 className="visually-hidden" id="st-support-list-title">{t(statusKey(status, true))}</h2>
        <div role="status">
          {changed && (
            <p className="st-status">
              {t('There is new activity in the requests.')}{' '}
              <button type="button" className="btn btn-link p-0 align-baseline" onClick={refresh}>{t('Refresh')}</button>
            </p>
          )}
        </div>
        <nav className="st-support__tabs" aria-label={t('Request status')}>
          {supportStatuses.map((s) => (
            <a key={s} className="st-support__tab" href={listUrl(s)} aria-current={s === status ? 'page' : undefined} onClick={(e) => followLink(e, listUrl(s))}>
              {t(statusKey(s, true))} <span className="st-support__tab-count">{data ? counts[s] : '—'}</span>
            </a>
          ))}
        </nav>
        <DelayedLoading active={!current && !failed} />
        {failed && (
          <div className="st-status st-status--error" role="alert">
            <p>{t(failed === 'forbidden' ? 'Access denied' : 'The server could not be reached. Check your connection, then try again.')}</p>
            {failed === 'network' && <button className="btn btn-st-ghost" type="button" onClick={retry}>{t('Try again')}</button>}
          </div>
        )}
        {current && current.requests.length === 0 && <p className="st-admin__section mb-0">{t(emptyText[status])}</p>}
        {current && current.requests.length > 0 && (
          <>
            <table className="st-admin__table" role="table">
              <thead role="rowgroup"><tr role="row">
                <th role="columnheader" scope="col">{t('User')}</th>
                <th role="columnheader" scope="col">{t('Topic')}</th>
                <th role="columnheader" scope="col">{t('Request')}</th>
                <th role="columnheader" scope="col">{t(when)}</th>
                <th role="columnheader" scope="col"><span className="visually-hidden">{t('Actions')}</span></th>
              </tr></thead>
              <tbody role="rowgroup">
                {current.requests.map((request) => {
                  const href = `${appRoutes.adminSupportRequest(request.id)}?returnTo=${encodeURIComponent(returnTo)}`
                  return (
                    <tr role="row" key={request.id}>
                      <td role="cell"><span className="st-admin__name">{request.email}</span></td>
                      <td role="cell"><span className="st-admin__mlabel">{t('Topic')}: </span>{t(topicKey(request.topic))}</td>
                      <td role="cell" className="st-support__cell-preview"><span className="st-admin__mlabel">{t('Request')}: </span><span className="st-support__preview">{request.preview}</span></td>
                      <td role="cell"><span className="st-admin__mlabel">{t(when)}: </span><time dateTime={request.updatedAt}>{utcDateTime(lang, request.updatedAt)} {t('UTC')}</time></td>
                      <td role="cell" className="st-admin__cell-actions">
                        <a className="btn btn-st-ghost" href={href} onClick={(e) => followLink(e, href)}
                           aria-label={t('Open request no. {0} from {1}', request.id, request.email ?? '')}>{t('Open request')}</a>
                      </td>
                    </tr>
                  )
                })}
              </tbody>
            </table>
            {current.pageCount > 1 && (
              <nav className="st-admin__pager" aria-label={t('Pagination')}>
                <span className="st-admin__count">{t('Page {0} of {1}', current.page, current.pageCount)}</span>
                <div className="st-admin__pager-links">
                  {current.page > 1 && <a className="btn btn-st-ghost" href={listUrl(status, current.page - 1)} onClick={(e) => followLink(e, listUrl(status, current.page - 1))}>{t('Previous page')}</a>}
                  {current.page < current.pageCount && <a className="btn btn-st-ghost" href={listUrl(status, current.page + 1)} onClick={(e) => followLink(e, listUrl(status, current.page + 1))}>{t('Next page')}</a>}
                </div>
              </nav>
            )}
          </>
        )}
      </section>
    </div>
  )
}
