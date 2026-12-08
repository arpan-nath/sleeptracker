// Formulaire et suppression : même contenu que Views/AdminEquipment, validation finale par le service partagé.
import { Fragment, useEffect, useRef, useState, type FormEvent } from 'react'
import { ApiError } from '../api/apiFetch'
import { deleteAdminProduct, getAdminCategories, getAdminProduct, saveAdminProduct, type Category, type EquipmentInput } from '../api/adminEquipment'
import { CharacterCount } from '../forms/CharacterCount'
import { counterId } from '../forms/formUtils'
import { useI18n } from '../i18n/context'
import type { MessageKey } from '../i18n/messages'
import { adminProductIdOf, adminEquipmentReturn, followLink, navigate, useLocation } from '../router'
import { usePageStyles } from '../usePageStyles'
import { DelayedLoading } from './adminLoading'
import css from '../../../backend-dotnet/sleeptracker/sleeptracker/wwwroot/css/pages/admin-equipment.css?inline'

type Field = keyof EquipmentInput
type Form = Record<Field, string>
const empty: Form = { name: '', description: '', nameEn: '', descriptionEn: '', nameEs: '', descriptionEs: '', imageUrl: '', affiliateUrl: '', categoryId: '', displayOrder: '0' }
type Language = 'en' | 'es'
const fields: Array<{ key: Field; label: MessageKey; help?: MessageKey; required?: MessageKey; type?: string; inputMode?: 'url'; max?: number; lang?: Language }> = [
  { key: 'name', label: 'Product name', help: 'Up to 200 characters.', required: 'Enter the product name.', max: 200 },
  { key: 'description', label: 'Product description', help: 'Describe the product factually, without health claims or promises of better sleep.', required: 'Describe the product.', type: 'textarea' },
  // Versions traduites (#96) : facultatives, regroupées par langue après la description française
  { key: 'nameEn', label: 'English name', max: 200, lang: 'en' },
  { key: 'descriptionEn', label: 'English description', type: 'textarea', lang: 'en' },
  { key: 'nameEs', label: 'Spanish name', max: 200, lang: 'es' },
  { key: 'descriptionEs', label: 'Spanish description', type: 'textarea', lang: 'es' },
  { key: 'categoryId', label: 'Product category', required: 'Choose a product category.', type: 'select' },
  { key: 'displayOrder', label: 'Display order', help: 'Lower numbers appear first. Products with the same order are sorted by name.', required: 'Enter a whole number for the display order.', type: 'number' },
  { key: 'affiliateUrl', label: 'Affiliate link', help: 'Use a full http:// or https:// merchant URL, without a username or password.', required: 'Enter the merchant link starting with http:// or https://.', type: 'url', max: 1000 },
  { key: 'imageUrl', label: 'Cover image URL (optional)', help: 'Use an http:// or https:// address, or a local path starting with /img/ (for example /img/demo/materiel/masque-de-nuit.webp).', inputMode: 'url', max: 1000 },
]
// Mêmes règles que ImageUrlRules.IsAllowed ; le serveur reste l'autorité.
const isWebUrl = (value: string) => {
  try { const url = new URL(value); return ['http:', 'https:'].includes(url.protocol) && !url.username && !url.password }
  catch { return false }
}
// Mêmes règles que AdminEquipmentService : une traduction demande le nom et la description, ou aucun des deux.
const translations: Array<{ lang: Language; legend: MessageKey; name: Field; description: Field; nameMissing: MessageKey; descriptionMissing: MessageKey }> = [
  { lang: 'en', legend: 'English version (optional)', name: 'nameEn', description: 'descriptionEn', nameMissing: 'Enter the English name, or clear the English description.', descriptionMissing: 'Enter the English description, or clear the English name.' },
  { lang: 'es', legend: 'Spanish version (optional)', name: 'nameEs', description: 'descriptionEs', nameMissing: 'Enter the Spanish name, or clear the Spanish description.', descriptionMissing: 'Enter the Spanish description, or clear the Spanish name.' },
]
const isImageUrl = (value: string) => isWebUrl(value) || (!value.includes('..') && /^\/img(\/[A-Za-z0-9_-][A-Za-z0-9._-]*)+$/.test(value))
export default function AdminEquipmentEditor({ remove = false }: { remove?: boolean }) {
  usePageStyles(css)
  const { t, lang } = useI18n()
  const { pathname, search } = useLocation()
  const id = adminProductIdOf(pathname)
  const back = adminEquipmentReturn(search)
  const [input, setInput] = useState<Form>(empty)
  const [categories, setCategories] = useState<Category[]>([])
  const [loaded, setLoaded] = useState(false)
  const [loadError, setLoadError] = useState<Error | null>(null)
  const [errors, setErrors] = useState<Record<string, string[]>>({})
  const [general, setGeneral] = useState('')
  const [saving, setSaving] = useState(false)
  const summaryRef = useRef<HTMLDivElement>(null)
  useEffect(() => {
    let active = true
    Promise.all([getAdminCategories(), id === null ? Promise.resolve(null) : getAdminProduct(id)]).then(([choices, product]) => {
      if (!active) return
      setCategories(choices)
      if (product) setInput({ name: product.name, description: product.description, nameEn: product.nameEn ?? '', descriptionEn: product.descriptionEn ?? '', nameEs: product.nameEs ?? '', descriptionEs: product.descriptionEs ?? '', imageUrl: product.imageUrl ?? '', affiliateUrl: product.affiliateUrl, categoryId: String(product.categoryId), displayOrder: String(product.displayOrder) })
      setLoaded(true)
    }).catch((e: unknown) => { if (active) setLoadError(e instanceof Error ? e : new Error()) })
    return () => { active = false }
    // La langue ne doit pas recharger le produit et effacer une saisie en cours.
  }, [id])
  useEffect(() => {
    let active = true
    getAdminCategories(lang).then(choices => { if (active) setCategories(choices) }).catch(() => {})
    return () => { active = false }
  }, [lang])
  useEffect(() => { if (general || Object.keys(errors).length) summaryRef.current?.focus() }, [general, errors])
  const finish = () => {
    const url = new URL(back, window.location.origin)
    url.searchParams.set('notice', remove ? 'deleted' : id === null ? 'created' : 'updated')
    navigate(url.pathname + url.search)
  }
  const submit = async (event: FormEvent) => {
    event.preventDefault()
    if (!loaded || saving) return
    const found: Record<string, string[]> = {}
    if (!remove) {
      for (const f of fields) if (f.required && !input[f.key].trim()) found[f.key] = [t(f.required)]
      const order = Number(input.displayOrder)
      if (!Number.isInteger(order) || order < -2147483648 || order > 2147483647) found.displayOrder = [t('Enter a whole number for the display order.')]
      const affiliate = input.affiliateUrl.trim()
      if (affiliate && !isWebUrl(affiliate)) found.affiliateUrl = [t('Use an HTTP or HTTPS affiliate URL without credentials.')]
      const image = input.imageUrl.trim()
      if (image && !isImageUrl(image)) found.imageUrl = [t('Use an HTTP or HTTPS image URL without credentials, or a path starting with /img/ that contains only unaccented letters, digits, hyphens, underscores and dots.')]
      for (const group of translations) {
        const [name, description] = [input[group.name].trim(), input[group.description].trim()]
        if (!name && description) found[group.name] = [t(group.nameMissing)]
        if (name && !description) found[group.description] = [t(group.descriptionMissing)]
      }
    }
    setErrors(found); setGeneral('')
    if (Object.keys(found).length) return
    setSaving(true)
    try {
      if (remove && id !== null) await deleteAdminProduct(id)
      else await saveAdminProduct(id, { ...input, categoryId: Number(input.categoryId), displayOrder: Number(input.displayOrder) })
      finish()
    } catch (e) {
      setGeneral(e instanceof ApiError ? e.message : t('The server could not be reached. Check your connection, then try again.'))
      if (e instanceof ApiError) setErrors(e.fieldErrors)
    } finally { setSaving(false) }
  }
  const renderField = (f: (typeof fields)[number]) => {
    const props = { id: `product-${f.key}`, value: input[f.key], lang: f.lang, onChange: (e: { target: { value: string } }) => setInput(current => ({ ...current, [f.key]: e.target.value })), 'aria-invalid': !!errors[f.key], 'aria-describedby': `product-${f.key}-error${f.help ? ` product-${f.key}-help` : ''}${f.max ? ` ${counterId(`product-${f.key}`)}` : ''}` }
    // Le dernier champ d'une langue n'a pas de marge basse : le fieldset la porte
    return <div className={f.lang && f.type === 'textarea' ? undefined : f.lang ? 'mb-3' : 'mb-4'} key={f.key}><label className="form-label" htmlFor={props.id}>{t(f.label)}</label>
      {f.type === 'textarea' ? <textarea className="form-control" rows={f.lang ? 4 : 5} {...props} /> : f.type === 'select' ? <select className="form-select" {...props}><option value="">{t('Select a category')}</option>{categories.map(c => <option key={c.id} value={c.id}>{c.name}</option>)}</select> : <input className="form-control" type={f.type ?? 'text'} inputMode={f.inputMode} autoComplete={f.inputMode ? 'off' : undefined} spellCheck={f.inputMode ? false : undefined} maxLength={f.max} step={f.type === 'number' ? 1 : undefined} min={f.type === 'number' ? -2147483648 : undefined} max={f.type === 'number' ? 2147483647 : undefined} {...props} />}
      <span id={`product-${f.key}-error`} className="st-equipment-admin__error">{errors[f.key]?.join(' ')}</span>{f.max && <CharacterCount fieldId={props.id} length={input[f.key].length} max={f.max} />}{f.help && <p id={`product-${f.key}-help`} className="st-equipment-admin__help">{t(f.help)}</p>}
    </div>
  }
  // Nom affiché dans la confirmation : langue courante, sinon français (même repli que le serveur)
  const translatedName = lang === 'en' ? input.nameEn.trim() : lang === 'es' ? input.nameEs.trim() : ''
  const [shownName, shownLanguage] = translatedName ? [translatedName, lang] : [input.name, 'fr']
  const title: MessageKey = remove ? 'Delete product' : id === null ? 'New product' : 'Edit product'
  const cancel = <a className="btn btn-st-ghost" href={back} onClick={e => followLink(e, back)}>{t('Cancel')}</a>
  return <div className="st-equipment-admin"><header className="st-admin__head"><h1 className="st-admin__title">{t(title)}</h1>{!remove && <p className="st-admin__intro">{t('Saved changes are immediately visible on the public equipment page.')}</p>}</header>
    {loadError && <div className="st-equipment-admin__notice" role="alert"><p>{loadError instanceof ApiError ? loadError.message : t('The server could not be reached. Check your connection, then try again.')}</p>{cancel}</div>}
    <DelayedLoading active={!loaded && !loadError} className="" />
    {(general || Object.keys(errors).length > 0) && <div className="st-equipment-admin__notice" role="alert" tabIndex={-1} ref={summaryRef}><p className="fw-semibold">{general || t('The product was not saved. Check the fields below.')}</p><ul>{Object.entries(errors).flatMap(([field, messages]) => messages.map(message => <li key={field + message}>{fields.some(f => f.key === field) ? <a href={`#product-${field}`}>{message}</a> : message}</li>))}</ul></div>}
    {loaded && <form className="st-equipment-admin__panel" noValidate onSubmit={e => { void submit(e) }}>
      {remove ? <><h2 className="st-equipment-admin__heading" lang={shownLanguage}>{shownName}</h2><p>{t('This permanently deletes the product, its comments, likes and click total. The category is kept. This cannot be undone.')}</p></> : <>
        <p className="st-equipment-admin__help">{t('Enter the name and description in French. The English and Spanish versions and the image URL are optional.')}</p>
        {fields.filter(f => !f.lang).map(f => <Fragment key={f.key}>
          {renderField(f)}
          {f.key === 'description' && translations.map(group => <fieldset key={group.lang} className="st-equipment-admin__lang" aria-describedby={`translation-${group.lang}-help`}>
            <legend className="st-equipment-admin__legend">{t(group.legend)}</legend>
            <p className="st-equipment-admin__help" id={`translation-${group.lang}-help`}>{t('Leave both fields empty to show the French version.')}</p>
            {fields.filter(field => field.lang === group.lang).map(renderField)}
          </fieldset>)}
        </Fragment>)}
      </>}
      <div className="st-equipment-admin__actions"><button className="btn btn-st" disabled={saving}>{t(remove ? 'Confirm deletion' : 'Save changes')}</button>{cancel}</div>
    </form>}
  </div>
}
