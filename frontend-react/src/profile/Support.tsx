// src/profile/Support.tsx — « Assistance » dans « Mon compte » (issue #109), comme Manage/Support.cshtml : demandes de
// l'utilisateur, non résolues d'abord ; une réponse du support non lue est signalée par le texte « Nouvelle réponse ».
import { useCallback, useEffect, useState } from 'react'
import { getMySupportRequests, type SupportPage } from '../api/support'
import { useI18n } from '../i18n/context'
import { appRoutes, followLink, useLocation } from '../router'
import { DelayedLoading } from '../shell/DelayedLoading'
import { useSupportUpdates } from '../shell/supportUnread'
import AccountNav from './AccountNav'
import { useProfileStyles } from './common'
import { chipClass, localDateTime, statusKey, topicKey, useSupportStyles } from './supportCommon'

export default function Support() {
  useProfileStyles()
  useSupportStyles()
  const { t, lang } = useI18n()
  const { search } = useLocation()
  const page = Math.max(1, Number(new URLSearchParams(search).get('p')) || 1)
  const [data, setData] = useState<SupportPage | null>(null)
  const [failed, setFailed] = useState(false)
  const [reload, setReload] = useState(0)

  useEffect(() => {
    let active = true
    getMySupportRequests(page)
      .then((result) => { if (active) { setData(result); setFailed(false) } })
      .catch(() => { if (active) setFailed(true) })
    return () => { active = false }
  }, [page, reload])
  const retry = () => { setFailed(false); setReload((n) => n + 1) }
  // Nouvelle réponse du support : la liste se met à jour (statut, « Nouvelle réponse »)
  useSupportUpdates(useCallback(() => setReload((n) => n + 1), []))

  const pageUrl = (n: number) => `${appRoutes.accountSupport}${n > 1 ? `?p=${n}` : ''}`
  const newUrl = appRoutes.newSupportRequest()

  return (
    <div className="container-xxl st-account">
      <header className="st-account__head">
        <h1 className="st-account__title">{t('My account')}</h1>
        <p className="st-account__sub">{t('Your profile, your password and your personal data.')}</p>
      </header>
      <div className="row g-4">
        <AccountNav current="support" />
        <div className="col-12 col-lg-9 col-xl-7 st-auth st-account__panel">
          <section className="st-account__card st-support" aria-labelledby="st-support-title">
            <div className="st-support__head">
              <div>
                <h2 className="st-account__card-title" id="st-support-title">{t('My requests')}</h2>
                <p className="st-auth__text mb-0">{t('Something not working? Write to us: the support team replies here, and you are notified in SleepTrack.')}</p>
              </div>
              <a className="btn btn-st" href={newUrl} onClick={(e) => followLink(e, newUrl)}>{t('New request')}</a>
            </div>

            <DelayedLoading active={!data && !failed} className="st-support__meta" />
            {failed && (
              <div className="st-status st-status--error" role="alert">
                <p>{t('The server could not be reached. Check your connection, then try again.')}</p>
                <button className="btn btn-st-ghost" type="button" onClick={retry}>{t('Try again')}</button>
              </div>
            )}
            {data && data.requests.length === 0 && <p className="st-support__empty">{t('You have no requests yet.')}</p>}
            {data && data.requests.length > 0 && (
              <>
                <ul className="st-support__list" role="list">
                  {data.requests.map((request) => {
                    const href = appRoutes.supportRequest(request.id)
                    return (
                      <li key={request.id}>
                        <a className={`st-support__item${request.unread ? ' is-unread' : ''}`} href={href} onClick={(e) => followLink(e, href)}>
                          <span className="st-support__row">
                            <span className="st-support__topic">{t(topicKey(request.topic))}</span>
                            <span className={`st-chip ${chipClass(request.status)}`}><span className="st-chip__dot" aria-hidden="true" />{t(statusKey(request.status, false))}</span>
                            {request.unread && <span className="st-support__new">{t('New reply')}</span>}
                          </span>
                          <span className="st-support__preview">{request.preview}</span>
                          <span className="st-support__meta">
                            {t('Request no. {0}', request.id)} · {t('Updated {0}', localDateTime(lang, request.updatedAt))}
                          </span>
                        </a>
                      </li>
                    )
                  })}
                </ul>
                {data.pageCount > 1 && (
                  <nav className="st-support__pager" aria-label={t('Pagination')}>
                    <span className="st-support__meta">{t('Page {0} of {1}', data.page, data.pageCount)}</span>
                    <span className="st-account__actions">
                      {data.page > 1 && <a className="btn btn-st-ghost" href={pageUrl(data.page - 1)} onClick={(e) => followLink(e, pageUrl(data.page - 1))}>{t('Previous page')}</a>}
                      {data.page < data.pageCount && <a className="btn btn-st-ghost" href={pageUrl(data.page + 1)} onClick={(e) => followLink(e, pageUrl(data.page + 1))}>{t('Next page')}</a>}
                    </span>
                  </nav>
                )}
              </>
            )}
          </section>
        </div>
      </div>
    </div>
  )
}
