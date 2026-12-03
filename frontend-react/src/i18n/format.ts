// src/i18n/format.ts — gabarits des textes .resx ({0}, {1:00}) et lecture des dates ISO.
/** Remplace {0}, {1}… et {1:00} (complété à deux chiffres), comme les chaînes de format .NET des .resx. */
export function format(template: string, ...args: Array<string | number>): string {
  return template.replace(/\{(\d)(?::(0+))?\}/g, (_, index: string, pad?: string) => {
    const value = args[Number(index)]
    if (value === undefined) return ''
    return pad ? String(value).padStart(pad.length, '0') : String(value)
  })
}

/** Date ISO « 2026-11-26 » lue comme une date locale (pas de décalage de fuseau). */
export const asDate = (iso: string) => new Date(`${iso}T00:00:00`)

/** Les API donnent les composantes locales et leur décalage ISO. L'affichage garde le fuseau du profil. */
export const localDate = (timestamp: string | null | undefined, fallback: string) => timestamp?.slice(0, 10) ?? fallback
export const localTime = (timestamp: string | null | undefined, fallback: string) => timestamp?.slice(11, 19) ?? fallback
