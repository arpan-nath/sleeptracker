// Création administrative : pas d'ouverture de session au nom du nouveau compte.
import { useEffect, useRef, useState, type FormEvent } from 'react'
import { ApiError } from '../api/apiFetch'
import { createAdminAccount, getCreationOptions, type CreationOptions, type NewAccount } from '../api/adminUsers'
import { CharacterCount } from '../forms/CharacterCount'
import { counterId } from '../forms/formUtils'
import { useI18n } from '../i18n/context'
import { messages, type MessageKey } from '../i18n/messages'
import { appRoutes, followLink, navigate } from '../router'
import { usePageStyles } from '../usePageStyles'
import { DelayedLoading } from './adminLoading'
import css from '../../../backend-dotnet/sleeptracker/sleeptracker/wwwroot/css/pages/admin-users.css?inline'

type Field = keyof NewAccount
const fields: { key: Field; label: MessageKey; required: MessageKey; type?: string; max?: number; personal?: boolean }[] = [
  { key: 'email', label: 'Email address', required: 'Enter the account email address.', type: 'email', max: 256 },
  { key: 'password', label: 'Password', required: 'Choose an initial password for this account.', type: 'password', max: 100 },
  { key: 'confirmPassword', label: 'Confirm the password', required: 'Re-enter the same password to confirm it.', type: 'password', max: 100 },
  { key: 'dateOfBirth', label: 'Date of birth', required: 'Enter the account holder’s date of birth.', type: 'date', personal: true },
  { key: 'timezone', label: 'Time zone', required: 'Choose a time zone from the list.', type: 'select', personal: true },
  { key: 'targetSleepHours', label: 'Sleep goal per night', required: 'Choose your sleep goal, between 4 and 12 hours.', type: 'select', personal: true },
  { key: 'goal', label: 'Personal goal', required: 'Describe the account holder’s personal goal.', type: 'textarea', personal: true },
  { key: 'preferredLanguage', label: 'Language', required: 'Choose French, English or Spanish.', type: 'select' },
]
export default function AdminUserCreate() {
  usePageStyles(css)
  const { t, lang } = useI18n()
  const [latestBirthDate] = useState(() => new Date(Date.now() - 86400000).toISOString().slice(0, 10))
  const [options, setOptions] = useState<CreationOptions | null>(null)
  const [roles, setRoles] = useState<string[]>(['User'])
  const [input, setInput] = useState<NewAccount>({ email: '', password: '', confirmPassword: '', dateOfBirth: '', timezone: '', targetSleepHours: 8, goal: '', preferredLanguage: lang })
  const [errors, setErrors] = useState<Record<string, string[]>>({})
  const [general, setGeneral] = useState('')
  const [busy, setBusy] = useState(false)
  const [reload, setReload] = useState(0)
  const summary = useRef<HTMLDivElement>(null)
  const personal = roles.some(r => r === 'User' || r === 'Redacteur')
  useEffect(() => {
    let active = true
    getCreationOptions().then(o => {
      if (!active) return
      setOptions(o); setGeneral('')
      setRoles(current => current.filter(r => o.allowedRoles.includes(r)))
      setInput(current => ({ ...current, timezone: current.timezone || o.defaultTimezone, targetSleepHours: current.targetSleepHours ?? o.defaultSleepHours }))
    }).catch((e: unknown) => { if (active) setGeneral(e instanceof ApiError ? e.message : t('The server could not be reached. Check your connection, then try again.')) })
    return () => { active = false }
  }, [reload, t])
  useEffect(() => { if (general || Object.keys(errors).length) summary.current?.focus() }, [general, errors])
  const submit = async (event: FormEvent) => {
    event.preventDefault()
    if (!options || busy) return
    const found: Record<string, string[]> = {}
    for (const f of fields) if ((!f.personal || personal) && !String(input[f.key] ?? '').trim()) found[f.key] = [t(f.required)]
    setErrors(found); setGeneral('')
    if (Object.keys(found).length) return
    setBusy(true)
    try {
      const result = await createAdminAccount({ ...input, dateOfBirth: personal ? input.dateOfBirth : null, targetSleepHours: personal ? Number(input.targetSleepHours) : null }, roles)
      navigate(appRoutes.adminUser(result.id))
    } catch (e) {
      setGeneral(e instanceof ApiError ? e.message : t('The server could not be reached. Check your connection, then try again.'))
      if (e instanceof ApiError) setErrors(e.fieldErrors)
      setInput(current => ({ ...current, password: '', confirmPassword: '' }))
    } finally { setBusy(false) }
  }
  // Les erreurs connues gardent la langue courante même si elle change après la soumission.
  const localized = (message: string) => {
    const key = (Object.keys(messages.en) as MessageKey[]).find(k => k === message || Object.values(messages).some(dictionary => dictionary[k] === message))
    return key ? t(key) : message
  }
  const field = (key: Field) => {
    const f = fields.find(f => f.key === key)!
    // Compteur des champs limités, sauf les mots de passe (comme admin-validation.js)
    const max = f.type === 'password' ? undefined : f.type === 'textarea' ? options?.maxGoalLength : f.max
    const props = { id: 'account-' + key, value: input[key] ?? '', 'aria-invalid': !!errors[key], 'aria-describedby': 'error-' + key + (key === 'password' ? ' password-help' : '') + (max ? ' ' + counterId('account-' + key) : ''), onChange: (e: { target: { value: string } }) => setInput(current => ({ ...current, [key]: e.target.value })) }
    return <div className={key === 'goal' ? 'col-12' : 'col-12 col-md-6'} key={key}><label className="form-label" htmlFor={props.id}>{t(f.label)}</label>
      {f.type === 'textarea' ? <textarea className="form-control" rows={2} maxLength={options?.maxGoalLength} {...props} /> : f.type === 'select' ? <select className="form-select" {...props}>
        {key === 'timezone' ? options?.timeZones.map(z => <option value={z.id} key={z.id}>{z.label}</option>) : key === 'targetSleepHours' ? options?.sleepHours.map(h => <option value={h} key={h}>{new Intl.NumberFormat(lang).format(h)}</option>) : <><option value="fr">Français</option><option value="en">English</option><option value="es">Español</option></>}
      </select> : <input className="form-control" type={f.type} maxLength={f.max} min={f.type === 'date' ? '1900-01-01' : undefined} max={f.type === 'date' ? latestBirthDate : undefined} autoComplete={f.type === 'password' ? 'new-password' : 'off'} {...props} />}
      <p className="st-user-admin__error mb-0" id={'error-' + key}>{errors[key]?.map(localized).join(' ')}</p>
      {max && <CharacterCount fieldId={'account-' + key} length={String(input[key] ?? '').length} max={max} />}
      {key === 'password' && <p className="st-admin__hint" id="password-help">{t('At least 8 characters, with an uppercase letter, a lowercase letter, a digit and a symbol.')}</p>}
    </div>
  }
  return <><header className="st-admin__head"><h1 className="st-admin__title">{t('Create account')}</h1><p className="st-admin__intro">{t('Create an account without leaving your administrator session. Share the initial password securely with its owner.')}</p></header>
    {(general || Object.keys(errors).length > 0) && <div className="st-user-admin__notice st-user-admin__notice--error" role="alert" tabIndex={-1} ref={summary}><p>{(general && localized(general)) || t('Your account was not created. Check the fields marked below.')}</p><ul>{Object.entries(errors).flatMap(([key, messages]) => messages.map(message => <li key={key + message}>{key === 'roles' || fields.some(f => f.key === key) ? <a href={key === 'roles' ? '#account-roles' : '#account-' + key}>{localized(message)}</a> : localized(message)}</li>))}</ul>{!options && <button className="btn btn-st-ghost" onClick={() => setReload(n => n + 1)}>{t('Try again')}</button>}</div>}
    <DelayedLoading active={!options && !general} className="" />
    {options && <section className="st-admin__card st-admin__section st-user-admin st-user-create"><form noValidate onSubmit={e => { void submit(e) }}><fieldset disabled={busy}><div className="row g-3">
      <fieldset className="col-12" id="account-roles" aria-describedby="error-roles" aria-invalid={!!errors.roles}><legend className="fs-6">{t('Roles')}</legend><p className="st-admin__intro">{t('Select User or Writer to also allow the personal space. Administrative roles grant only their own permissions.')}</p><div className="d-flex flex-wrap gap-3 mt-2">{options.allowedRoles.map(role => <div className="form-check" key={role}><input className="form-check-input" type="checkbox" id={'role-' + role} checked={roles.includes(role)} onChange={e => { setRoles(current => e.target.checked ? [...current, role] : current.filter(r => r !== role)); setErrors({}) }} /><label className="form-check-label" htmlFor={'role-' + role}>{t(role as MessageKey)}</label></div>)}</div><p className="st-user-admin__error mb-0" id="error-roles">{errors.roles?.map(localized).join(' ')}</p></fieldset>
      {field('email')}{field('password')}{field('confirmPassword')}
      <div className="col-12"><p className="st-admin__hint mb-3">{t('Personal fields are required only for User or Writer roles. Administrative accounts do not need a sleep profile.')}</p><fieldset hidden={!personal} disabled={!personal}><legend className="fs-6">{t('Personal profile')}</legend><div className="row g-3">{fields.filter(f => f.personal).map(f => field(f.key))}</div></fieldset></div>
      {field('preferredLanguage')}
    </div><div className="d-flex flex-wrap gap-2 mt-4"><button className="btn btn-st" disabled={busy}>{t('Create account')}</button><a className="btn btn-st-ghost" href={appRoutes.adminUsers} onClick={e => followLink(e, appRoutes.adminUsers)}>{t('Cancel')}</a></div></fieldset></form></section>}
  </>
}
