// src/shell/screenCache.ts — court cache en mémoire (stale-while-revalidate, 60 s max) partagé entre les écrans React
// pour éviter les écrans vides et le flash « Chargement… » lors des allers-retours entre pages.
const CACHE_TTL_MS = 60_000
const MAX_CACHE_ENTRIES = 60

type CacheEntry = { value: unknown; savedAt: number }
const cache = new Map<string, CacheEntry>()

/** Lit une entrée récente du cache en mémoire (au plus 60 s), ou null si absente/expirée. */
export function readScreenCache<T>(key: string): T | null {
  const entry = cache.get(key)
  if (!entry) return null
  if (Date.now() - entry.savedAt > CACHE_TTL_MS) {
    cache.delete(key)
    return null
  }
  return entry.value as T
}

/** Enregistre une réponse fraîche dans le cache borné en mémoire. */
export function writeScreenCache<T>(key: string, value: T): void {
  if (cache.has(key)) cache.delete(key)
  cache.set(key, { value, savedAt: Date.now() })
  if (cache.size > MAX_CACHE_ENTRIES) {
    const oldest = cache.keys().next().value
    if (oldest !== undefined) cache.delete(oldest)
  }
}

export function deleteScreenCache(key: string): void {
  cache.delete(key)
}

export function clearScreenCache(): void {
  cache.clear()
}
