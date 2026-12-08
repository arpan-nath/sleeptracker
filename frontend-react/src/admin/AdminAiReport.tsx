import AdminNotice from './AdminNotice'
// src/admin/AdminAiReport.tsx — rapport administratif IA de la colonne latérale (issue #86), comme
// Views/Shared/_AdminAiReport.cshtml et wwwroot/js/admin-summary.js : générer ou rafraîchir le rapport de la période
// affichée (sinon les 30 derniers jours), le lire en grand, prévisualiser puis télécharger son PDF.
// Le texte vient du serveur (AdminSummaryService) ; les liens de suivi sont définis ici, jamais par le modèle.
import { useEffect, useRef, useState, type ReactNode } from 'react'
import { ApiError } from '../api/apiFetch'
import { generateSummary, getLatestSummary, getSummaryPdf, type SummaryResult, type SummarySelection } from '../api/adminSummary'
import { useI18n } from '../i18n/context'
import type { MessageKey } from '../i18n/messages'
import { appRoutes, followLink } from '../router'
import { useSummarySelection } from './summarySelection'

const sectionTitles: Record<string, MessageKey> = {
  accounts: 'Accounts and applications', reports: 'Reports', credits: 'Credits', articles: 'Articles', equipment: 'Equipment',
}
const factLabels: Record<string, MessageKey> = {
  'All registered accounts': 'Total registered accounts', 'Suspended accounts': 'Suspended accounts',
  'Pending writer applications': 'Pending writer applications', 'All completed reports': 'Total completed reports',
  'All purchased credits': 'Total purchased credits', 'Pending articles': 'Pending articles', 'Published articles': 'Published articles',
  'Catalog products': 'Catalog products', 'All affiliate clicks': 'Lifetime affiliate clicks',
}
const reviewLinks: Record<string, { label: MessageKey; href: string }> = {
  'Pending writer applications': { label: 'Review pending writer applications', href: `${appRoutes.adminWriterApplications}?status=Pending` },
  'Suspended accounts': { label: 'View suspended accounts', href: `${appRoutes.adminUsers}?status=Suspended` },
  'Pending articles': { label: 'Review submitted articles', href: `${appRoutes.adminArticles}?state=Submitted` },
  'Published articles': { label: 'View published articles', href: `${appRoutes.adminArticles}?state=Published` },
  'Catalog products': { label: 'View the equipment catalog', href: appRoutes.adminEquipment },
}
const todayLinks: Record<string, { label: MessageKey; href: (date: string) => string }> = {
  applications: { label: 'Pending writer applications', href: () => `${appRoutes.adminWriterApplications}?status=Pending` },
  articles: { label: 'Pending articles', href: () => `${appRoutes.adminArticles}?state=Submitted` },
  deletion: { label: 'Deletions recorded today', href: (d) => `${appRoutes.adminAudit}?importance=deletion&from=${d}&to=${d}` },
  sensitive: { label: 'Sensitive actions recorded today', href: (d) => `${appRoutes.adminAudit}?importance=sensitive&from=${d}&to=${d}` },
}

/** Sélection par défaut de _AdminAiReport.cshtml : 30 derniers jours (UTC), par jour, comparée à la période précédente. */
function defaultSelection(): SummarySelection {
  const today = new Date()
  const iso = (date: Date) => date.toISOString().slice(0, 10)
  return { from: iso(new Date(today.getTime() - 29 * 86_400_000)), to: iso(today), period: 'Day', comparisonMode: 'Previous', referenceFrom: '', referenceTo: '' }
}

type Reader = { kind: 'report' } | { kind: 'pdf'; status: MessageKey | null; url: string | null }

// Rapport replié dans la colonne : le choix suit l'admin d'une page à l'autre (le composant est remonté et le rapport
// restauré depuis le cache du serveur), jusqu'à la fermeture de l'onglet ou la prochaine génération.
const hiddenKey = 'st-admin-report-hidden'
const readHidden = () => { try { return sessionStorage.getItem(hiddenKey) === '1' } catch { return false } }
const storeHidden = (hidden: boolean) => {
  try { if (hidden) sessionStorage.setItem(hiddenKey, '1'); else sessionStorage.removeItem(hiddenKey) } catch { /* stockage indisponible : choix limité à la page */ }
}

export default function AdminAiReport() {
  const { t, lang } = useI18n()
  const shared = useSummarySelection()
  const [fallback] = useState(defaultSelection)
  const selection = shared ?? fallback
  const key = JSON.stringify(selection)
  const [result, setResult] = useState<SummaryResult | null>(null)
  const [status, setStatus] = useState<MessageKey | null>(null)
  const [busy, setBusy] = useState(false)
  const [generating, setGenerating] = useState(false)
  const [failed, setFailed] = useState(false)
  const [reader, setReader] = useState<Reader | null>(null)
  const [hidden, setHidden] = useState(readHidden)
  const toggleHidden = () => { storeHidden(!hidden); setHidden(!hidden) }
  const request = useRef(0)
  const shown = useRef(false)
  const dialog = useRef<HTMLDialogElement>(null)
  const opener = useRef<HTMLButtonElement | null>(null)

  // Nouvelle période : on abandonne la requête en cours et on restaure le rapport conservé pour cette période, s'il existe
  useEffect(() => {
    const requests = request
    const id = ++requests.current
    const hadReport = shown.current
    queueMicrotask(() => { if (request.current === id) { setBusy(true); setResult(null); setReader(null) } })
    getLatestSummary(JSON.parse(key) as SummarySelection, lang)
      .then((latest) => {
        if (request.current !== id) return
        setResult(latest ?? null)
        shown.current = !!latest
        setStatus(latest ? 'Last report restored. It is kept for 30 minutes.' : hadReport ? 'The period changed. Generate a new report.' : null)
      })
      .catch((error: unknown) => {
        if (request.current === id) setStatus(error instanceof ApiError && error.status === 403 ? 'Your access changed. Reload this page.' : 'The AI is unavailable or its response could not be validated. Try again later.')
      })
      .finally(() => { if (request.current === id) setBusy(false) })
    // Invalide aussi les réponses tardives après un changement de langue ou la sortie de l’administration.
    return () => { ++requests.current }
  }, [key, lang])

  // Fichier PDF en mémoire : libéré à la fermeture de la fenêtre ou au remplacement
  const pdfUrl = reader?.kind === 'pdf' ? reader.url : null
  useEffect(() => () => { if (pdfUrl) URL.revokeObjectURL(pdfUrl) }, [pdfUrl])

  const generate = async () => {
    const id = ++request.current
    setBusy(true); setGenerating(true); setResult(null); setReader(null); setStatus('Preparing your administrative report…')
    try {
      const generated = await generateSummary(selection, lang)
      if (request.current !== id) return
      setResult(generated); shown.current = true; setFailed(false); setStatus('Summary generated.')
      // Un rapport demandé à l'instant se lit tout de suite
      storeHidden(false); setHidden(false)
    } catch (error) {
      if (request.current !== id) return
      const code = error instanceof ApiError ? error.status : 0
      setFailed(true)
      setStatus(code === 403 ? 'Your access changed. Reload this page.' : code === 429 ? 'Too many requests. Wait one minute before trying again.'
        : code === 422 ? 'The selected period is invalid. Update the filters.' : code === 504 ? 'The AI took too long to respond. Try again.'
        : 'The AI is unavailable or its response could not be validated. Try again later.')
    } finally {
      if (request.current === id) { setBusy(false); setGenerating(false) }
    }
  }

  const open = (next: Reader, button: HTMLButtonElement) => {
    opener.current = button
    setReader(next)
    if (!dialog.current?.open) dialog.current?.showModal()
  }
  const close = () => dialog.current?.close()

  const previewPdf = async (button: HTMLButtonElement) => {
    if (!result) return
    const id = request.current
    open({ kind: 'pdf', status: 'Preparing the PDF preview…', url: null }, button)
    try {
      const blob = await getSummaryPdf(result.generatedAt, lang)
      if (request.current !== id) return
      setReader((current) => current?.kind === 'pdf' ? { kind: 'pdf', status: null, url: URL.createObjectURL(blob) } : current)
    } catch (error) {
      if (request.current !== id) return
      const code = error instanceof ApiError ? error.status : 0
      setReader((current) => current?.kind === 'pdf' ? {
        kind: 'pdf', url: null,
        status: code === 410 ? 'This report has expired or was replaced. Refresh the report before exporting it.'
          : code === 403 ? 'Your access changed. Reload this page.' : 'The AI is unavailable or its response could not be validated. Try again later.',
      } : current)
    }
  }

  // Téléchargement compté dans l'audit (download=true), comme le lien « Télécharger le PDF » de Razor
  const downloadPdf = async () => {
    if (!result) return
    const id = request.current
    try {
      const blob = await getSummaryPdf(result.generatedAt, lang, true)
      if (request.current !== id) return
      const url = URL.createObjectURL(blob)
      const link = document.createElement('a')
      link.href = url
      link.download = `sleeptrack-admin-${result.data.from}-${result.data.to}.pdf`
      link.click()
      setTimeout(() => URL.revokeObjectURL(url), 1000)
    } catch (error) {
      if (request.current !== id) return
      setReader({ kind: 'pdf', url: pdfUrl, status: error instanceof ApiError && error.status === 410
        ? 'This report has expired or was replaced. Refresh the report before exporting it.' : 'The AI is unavailable or its response could not be validated. Try again later.' })
    }
  }

  const dates = `${(result?.data ?? selection).from} — ${(result?.data ?? selection).to} (UTC)`
  const number = (value: number) => value.toLocaleString(lang)

  const content = (data: SummaryResult): ReactNode => {
    const { report } = data
    const partial = data.data.metrics.some((m) => !m.currentComplete || (data.data.comparisonMode !== 0 && !m.previousComplete))
    const today = data.data.today
    return (
      <>
        {partial && <p className="st-admin__count">{t('Some figures are incomplete. Comparisons for those metrics are unavailable.')}</p>}
        <p className="st-admin__count">{t('Generated on')} {new Date(data.generatedAt.endsWith('Z') ? data.generatedAt : `${data.generatedAt}Z`).toLocaleString(lang, { timeZone: 'UTC' })} (UTC)</p>
        <p className="st-admin__count">{t('This report reflects its generation time. Refresh it to include recent changes.')}</p>
        <h3 className="st-admin__h2">{t('Period review')}</h3>
        <p className="st-admin__count">{data.data.comparisonMode === 0 ? t('StatisticsComparisonMode.None') : `${t('Reference period')} : ${data.data.previousFrom} — ${data.data.previousTo} (UTC)`}</p>
        <p>{report.overview}</p>
        {report.sections.filter((s) => s.key in sectionTitles).map((section) => {
          const facts = (data.data.sections?.find((s) => s.key === section.key)?.currentState ?? []).filter((f) => f.label in factLabels)
          const links = facts.filter((f) => f.value > 0 && f.label in reviewLinks)
          return (
            <div key={section.key}>
              <h3 className="st-admin__h2">{t(sectionTitles[section.key])}</h3>
              {facts.length > 0 && <ul className="st-admin__count">{facts.map((f) => <li key={f.label}>{t(factLabels[f.label])} : {number(f.value)}</li>)}</ul>}
              <p>{section.assessment}</p>
              <p><strong>{t('Items to review')} : </strong>{section.attention}</p>
              {links.length > 0 && <ul>{links.map((f) => {
                const link = reviewLinks[f.label]
                return <li key={f.label}><a href={link.href} onClick={(e) => { followLink(e, link.href); close() }}>{t(link.label)}</a></li>
              })}</ul>}
            </div>
          )
        })}
        {today && (
          <section aria-label={t('To review today')}>
            <h3 className="st-admin__h2">{t('To review today')}</h3>
            <p className="st-admin__count">{today.date} (UTC)</p>
            <p className="st-admin__count">{t('Current queues and events recorded today (UTC), independent of the selected period. No action is taken automatically.')}</p>
            <ul>{today.items.filter((item) => item.key in todayLinks && item.count > 0).map((item) => {
              const link = todayLinks[item.key]
              const href = link.href(today.date)
              return (
                <li key={item.key}>
                  <a href={href} onClick={(e) => { followLink(e, href); close() }}>{t(link.label)} : {number(item.count)}</a>
                  {(item.oldestPendingDays != null || item.key === 'articles') && <p className="st-admin__count">
                    {item.oldestPendingDays != null ? t('Oldest pending application: {0} days.', number(item.oldestPendingDays)) : t('Article waiting time is unavailable.')}
                  </p>}
                </li>
              )
            })}</ul>
            <p>{report.todaySummary || (today.items.length === 0 ? t('No items identified in the tracked queues and authorized events.') : '')}</p>
          </section>
        )}
        <h3 className="st-admin__h2">{t('Report limitations')}</h3>
        <p>{report.limitations}</p>
        <p className="st-admin__count">{t('AI-generated interpretation, not a verified explanation of the causes.')}</p>
      </>
    )
  }

  return (
    <section className="st-admin__card st-admin-report p-3" aria-labelledby="admin-ai-title" aria-busy={busy}>
      <h2 className="st-admin__h2" id="admin-ai-title">{t('Administrative AI report')}</h2>
      <p className="st-admin__count st-admin-report__desc">{t('A detailed review of your authorized sections and the selected period.')}</p>
      <p className="st-admin__count st-admin-report__dates">{dates}</p>
      <button className="btn btn-st w-100" type="button" disabled={generating} onClick={() => { void generate() }}>
        {t(result ? 'Refresh my report' : failed ? 'Try again' : 'Generate my report')}
      </button>
      {result && <>
        <button className="btn btn-st-ghost w-100 mt-2" type="button" aria-haspopup="dialog" onClick={(e) => open({ kind: 'report' }, e.currentTarget)}>{t('Expand report')}</button>
        <button className="btn btn-st-ghost w-100 mt-2" type="button" aria-haspopup="dialog" onClick={(e) => { void previewPdf(e.currentTarget) }}>{t('Preview PDF')}</button>
        <button className="btn btn-st-ghost w-100 mt-2" type="button" aria-controls="admin-ai-body" aria-expanded={!hidden} onClick={toggleHidden}>
          {t(hidden ? 'Show report' : 'Hide report')}
        </button>
      </>}
      <AdminNotice text={status ? t(status) : ''} temporary={status === 'Summary generated.' || status === 'Last report restored. It is kept for 30 minutes.'} tone={failed ? 'danger' : 'success'} />
      {result && <div className="st-admin-report__body" id="admin-ai-body" tabIndex={0} role="region" aria-label={t('Administrative AI report')} hidden={hidden}>
        {content(result)}
      </div>}

      {/* Fenêtre de lecture (rapport agrandi ou aperçu PDF) : <dialog> natif, focus piégé, Échap ferme, retour au bouton */}
      <dialog ref={dialog} className="st-admin-report-modal w-100 border-0 p-0 bg-transparent" aria-labelledby="admin-ai-reader-title"
              onClose={() => { setReader(null); opener.current?.focus() }}>
        {/* .modal statique : variables Bootstrap (marges, coins) du modal Razor, sans son positionnement fixe */}
        <div className="modal d-block position-static h-auto"><div className="modal-dialog modal-xl modal-dialog-scrollable my-0">
          <div className="modal-content">
            <div className="modal-header gap-3">
              <h2 className="modal-title st-admin__h2" id="admin-ai-reader-title">{t('Administrative AI report')}</h2>
              <button type="button" className="btn btn-st-ghost flex-shrink-0 ms-auto" onClick={close}>{t('Close report')}</button>
            </div>
            <div className="modal-body">
              {reader?.kind === 'report' && result && <div><p className="st-admin__count">{dates}</p>{content(result)}</div>}
              {reader?.kind === 'pdf' && (
                <>
                  {reader.status && <p role="status">{t(reader.status)}</p>}
                  {reader.url && <>
                    <p className="d-flex flex-wrap gap-3 align-items-center">
                      <button type="button" className="btn btn-st" onClick={() => { void downloadPdf() }}>{t('Download PDF')}</button>
                      <a href={reader.url} target="_blank" rel="noopener">{t('Open PDF preview in a new tab')}</a>
                    </p>
                    <iframe className="st-admin-report-modal__pdf" title={t('Preview PDF')} src={reader.url} />
                  </>}
                </>
              )}
            </div>
          </div>
        </div></div>
      </dialog>
    </section>
  )
}
