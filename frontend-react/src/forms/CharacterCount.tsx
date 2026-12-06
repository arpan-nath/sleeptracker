// src/forms/CharacterCount.tsx — compteur « {0} / {1} caractères » des formulaires d'administration (issue #86), comme
// wwwroot/js/admin-validation.js côté Razor : placé après l'erreur du champ, lié au champ par aria-describedby
// (counterId). Les mots de passe n'en ont pas.
import { useI18n } from '../i18n/context'
import { counterId } from './formUtils'

export function CharacterCount({ fieldId, length, max }: {
  fieldId: string
  length: number
  max: number
}) {
  const { t } = useI18n()
  return <p className="st-admin__hint" id={counterId(fieldId)}>{t('{0} / {1} characters', length, max)}</p>
}
