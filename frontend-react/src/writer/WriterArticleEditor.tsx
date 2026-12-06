// src/writer/WriterArticleEditor.tsx — créer ou modifier un article du rédacteur (issue #86), comme
// Views/WriterArticles/Edit.cshtml et Views/Shared/_ArticleFields.cshtml : mêmes champs, aides, messages et retour
// à « Mes articles » après l'enregistrement. Un article soumis ou publié n'est plus modifiable : retour à son détail.
import { useEffect, useRef, useState, type FormEvent } from 'react'
import { ApiError } from '../api/apiFetch'
import { getArticleTypes, getMyArticle, saveArticle, type ArticleInput } from '../api/writerArticles'
import { useI18n } from '../i18n/context'
import type { MessageKey } from '../i18n/messages'
import { appRoutes, followLink, navigate, useLocation, writerArticleIdOf } from '../router'
import { useWriterStyles } from './common'

type Field = keyof ArticleInput
type Errors = Partial<Record<Field, string[]>>

const emptyInput: ArticleInput = { title: '', slug: '', typeId: null, summary: '', body: '', coverImageUrl: '', tagsText: '' }

// Champs obligatoires et leur message, comme data-st-required dans _ArticleFields (validés aussi par l'API)
const required: Array<[Field, MessageKey]> = [
  ['title', 'Enter an article title.'],
  ['typeId', 'Choose an article type.'],
  ['summary', 'Write a short summary of the article.'],
  ['body', 'Write the article content.'],
]

// Ordre des champs dans le formulaire, pour le résumé des erreurs
const fieldOrder: Field[] = ['title', 'slug', 'typeId', 'summary', 'body', 'coverImageUrl', 'tagsText']
const fieldId = (field: Field) => `article-${field}`

type Load = { status: 'loading' } | { status: 'error' } | { status: 'notFound' } | { status: 'ready'; types: Array<{ id: number; name: string }> }

export default function WriterArticleEditor() {
  useWriterStyles()
  const { t } = useI18n()
  const { pathname } = useLocation()
  const id = writerArticleIdOf(pathname)
  const titleKey: MessageKey = id === null ? 'New article' : 'Edit article'
  const [load, setLoad] = useState<Load>({ status: 'loading' })
  const [input, setInput] = useState<ArticleInput>(emptyInput)
  const [errors, setErrors] = useState<Errors>({})
  const [summary, setSummary] = useState<string[]>([])
  const [saving, setSaving] = useState(false)
  const summaryRef = useRef<HTMLDivElement>(null)

  useEffect(() => {
    let active = true
    Promise.all([getArticleTypes(), id === null ? Promise.resolve(null) : getMyArticle(id)])
      .then(([types, article]) => {
        if (!active) return
        if (article && !article.editable) { navigate(appRoutes.writerArticle(article.id), { replace: true }); return }
        if (article) {
          setInput({
            title: article.title, slug: article.slug, typeId: article.typeId, summary: article.summary, body: article.body,
            coverImageUrl: article.coverImageUrl ?? '', tagsText: article.tags.join(', '),
          })
        }
        setLoad({ status: 'ready', types })
      })
      .catch((error: unknown) => { if (active) setLoad({ status: error instanceof ApiError && error.status === 404 ? 'notFound' : 'error' }) })
    return () => { active = false }
  }, [id])

  useEffect(() => { if (summary.length > 0) summaryRef.current?.focus() }, [summary])

  const set = (field: Field, value: string) =>
    setInput((current) => ({ ...current, [field]: field === 'typeId' ? (value ? Number(value) : null) : value }))

  const showErrors = (found: Errors, general: string[] = []) => {
    setErrors(found)
    setSummary([...general, ...fieldOrder.flatMap((field) => found[field] ?? [])])
  }

  const submit = async (event: FormEvent) => {
    event.preventDefault()
    const missing: Errors = {}
    for (const [field, message] of required) {
      const value = input[field]
      if (value === null || (typeof value === 'string' && !value.trim())) missing[field] = [t(message)]
    }
    if (Object.keys(missing).length > 0) { showErrors(missing); return }

    setSaving(true)
    try {
      await saveArticle(id, input)
      navigate(`${appRoutes.writerArticles}?notice=${id === null ? 'saved' : 'updated'}`)
    } catch (error) {
      if (error instanceof ApiError && error.status === 404) setLoad({ status: 'notFound' })
      else if (error instanceof ApiError && Object.keys(error.fieldErrors).length > 0) {
        const found: Errors = {}
        const general: string[] = []
        for (const [key, messages] of Object.entries(error.fieldErrors)) {
          if ((fieldOrder as string[]).includes(key)) found[key as Field] = messages
          else general.push(...messages)
        }
        showErrors(found, general)
      } else {
        showErrors({}, [error instanceof ApiError ? error.message : t('Your articles could not be loaded. Check your connection, then try again.')])
      }
    } finally {
      setSaving(false)
    }
  }

  const cancel = (
    <a className="btn btn-st-ghost" href={appRoutes.writerArticles} onClick={(e) => followLink(e, appRoutes.writerArticles)}>{t('Cancel')}</a>
  )

  // Attributs d'accessibilité d'un champ : aide, erreur liée et état invalide
  const a11y = (field: Field, help: boolean) => ({
    id: fieldId(field),
    'aria-invalid': errors[field] ? true : undefined,
    'aria-describedby': [help ? `${fieldId(field)}-help` : '', errors[field] ? `${fieldId(field)}-error` : ''].filter(Boolean).join(' ') || undefined,
  })
  const error = (field: Field) => errors[field] && (
    <span className="st-article-admin__error" id={`${fieldId(field)}-error`}>{errors[field]!.join(' ')}</span>
  )

  return (
    <div className="container-xxl st-admin st-article-admin">
      <header className="st-admin__head">
        <h1 className="st-admin__title">{t(titleKey)}</h1>
        <p className="st-admin__intro">{t('Save your draft, then submit it from My articles. An administrator must approve publication.')}</p>
      </header>

      {load.status === 'loading' && <p className="st-app-state" role="status">{t('Loading…')}</p>}
      {load.status === 'notFound' && <div className="st-article-admin__panel"><p>{t('This article does not exist.')}</p>{cancel}</div>}
      {load.status === 'error' && (
        <div className="st-app-state st-app-state--error" role="alert">
          <p>{t('Your articles could not be loaded. Check your connection, then try again.')}</p>{cancel}
        </div>
      )}

      {load.status === 'ready' && (
        <>
          {summary.length > 0 && (
            <div className="st-article-admin__notice" role="alert" tabIndex={-1} ref={summaryRef}>
              <p className="fw-semibold">{t('The article was not saved. Check the fields below.')}</p>
              <ul className="mb-0">
                {fieldOrder.flatMap((field) => (errors[field] ?? []).map((message) => (
                  <li key={`${field}-${message}`}><a href={`#${fieldId(field)}`}>{message}</a></li>
                )))}
                {summary.filter((message) => !fieldOrder.some((field) => errors[field]?.includes(message))).map((message) => (
                  <li key={message}>{message}</li>
                ))}
              </ul>
            </div>
          )}
          <form className="st-article-admin__panel" noValidate onSubmit={(e) => { void submit(e) }}>
            <p className="st-article-admin__help">{t('Title, type, summary and body are required.')}</p>
            <div className="mb-4">
              <label className="form-label" htmlFor={fieldId('title')}>{t('Article title')}</label>
              <input className="form-control" maxLength={200} value={input.title} onChange={(e) => set('title', e.target.value)} {...a11y('title', true)} />
              {error('title')}
              <p className="st-article-admin__help" id={`${fieldId('title')}-help`}>{t('Up to 200 characters.')}</p>
            </div>
            <div className="row g-3 mb-4">
              <div className="col-12 col-xl-7">
                <label className="form-label" htmlFor={fieldId('slug')}>{t('Slug (optional)')}</label>
                <input className="form-control" maxLength={200} value={input.slug} onChange={(e) => set('slug', e.target.value)} {...a11y('slug', true)} />
                {error('slug')}
                <p className="st-article-admin__help" id={`${fieldId('slug')}-help`}>{t('Leave blank to generate from the title. Use letters a-z, digits and hyphens.')}</p>
              </div>
              <div className="col-12 col-xl-5">
                <label className="form-label" htmlFor={fieldId('typeId')}>{t('Article type')}</label>
                <select className="form-select" value={input.typeId ?? ''} onChange={(e) => set('typeId', e.target.value)} {...a11y('typeId', false)}>
                  <option value="">{t('Select a type')}</option>
                  {load.types.map((type) => <option key={type.id} value={type.id}>{type.name}</option>)}
                </select>
                {error('typeId')}
              </div>
            </div>
            <div className="mb-4">
              <label className="form-label" htmlFor={fieldId('summary')}>{t('Article summary')}</label>
              <textarea className="form-control" rows={3} maxLength={1000} value={input.summary} onChange={(e) => set('summary', e.target.value)} {...a11y('summary', true)} />
              {error('summary')}
              <p className="st-article-admin__help" id={`${fieldId('summary')}-help`}>{t('Up to 1000 characters, shown in the public article list.')}</p>
            </div>
            <div className="mb-4">
              <label className="form-label" htmlFor={fieldId('body')}>{t('Article body')}</label>
              <p className="st-article-admin__help" id={`${fieldId('body')}-help`}>{t('Separate paragraphs with a blank line. Use ## for headings and - for list items. HTML is not accepted.')}</p>
              <textarea className="form-control" rows={12} value={input.body} onChange={(e) => set('body', e.target.value)} {...a11y('body', true)} />
              {error('body')}
            </div>
            <div className="mb-4">
              <label className="form-label" htmlFor={fieldId('coverImageUrl')}>{t('Cover image URL (optional)')}</label>
              <input className="form-control" type="url" maxLength={1000} value={input.coverImageUrl} onChange={(e) => set('coverImageUrl', e.target.value)} {...a11y('coverImageUrl', true)} />
              {error('coverImageUrl')}
              <p className="st-article-admin__help" id={`${fieldId('coverImageUrl')}-help`}>{t('Use an absolute http:// or https:// image URL.')}</p>
            </div>
            <div className="mb-4">
              <label className="form-label" htmlFor={fieldId('tagsText')}>{t('Tags (optional)')}</label>
              <input className="form-control" value={input.tagsText} onChange={(e) => set('tagsText', e.target.value)} {...a11y('tagsText', true)} />
              {error('tagsText')}
              <p className="st-article-admin__help" id={`${fieldId('tagsText')}-help`}>{t('Separate tags with commas. New tags are created when saving; 100 characters maximum per tag.')}</p>
            </div>
            <div className="st-article-admin__actions">
              <button className="btn btn-st" type="submit" disabled={saving}>{t(id === null ? 'Save draft' : 'Save changes')}</button>
              {cancel}
            </div>
          </form>
        </>
      )}
    </div>
  )
}
