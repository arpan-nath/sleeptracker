// src/admin/adminCache.ts — court cache en mémoire (stale-while-revalidate, 60 s max) entre les onglets admin
// pour éviter les écrans vides et le flash « Chargement… » lors des allers-retours.
const CACHE_TTL_MS = 60_000
const MAX_CACHE_ENTRIES = 40

type CacheEntry = { value: unknown; savedAt: number }
const cache = new Map<string, CacheEntry>()

/** Lit une entrée récente du cache en mémoire (au plus 60 s), ou null si absente/expirée. */
export function readAdminCache<T>(key: string): T | null {
  const entry = cache.get(key)
  if (!entry) return null
  if (Date.now() - entry.savedAt > CACHE_TTL_MS) {
    cache.delete(key)
    return null
  }
  return entry.value as T
}

/** Enregistre une réponse fraîche dans le cache borné en mémoire. */
export function writeAdminCache<T>(key: string, value: T): void {
  if (cache.has(key)) cache.delete(key)
  cache.set(key, { value, savedAt: Date.now() })
  if (cache.size > MAX_CACHE_ENTRIES) {
    const oldest = cache.keys().next().value
    if (oldest !== undefined) cache.delete(oldest)
  }
}

export function deleteAdminCache(key: string): void {
  cache.delete(key)
}

export function clearAdminCache(): void {
  cache.clear()
}
