// src/api/useApi.ts — lecture d'une API dans un écran : données, erreur, relecture. Même schéma que le client React
// (promesse dans l'effet, résultat ignoré si l'écran a changé entre-temps).
import { useCallback, useEffect, useState } from 'react'

interface ApiState<T> { data: T | null; error: unknown; loading: boolean }

export function useApi<T>(fetcher: () => Promise<T>, key: unknown): ApiState<T> & { reload: () => void } {
  const [state, setState] = useState<ApiState<T>>({ data: null, error: null, loading: true })
  const [tick, setTick] = useState(0)
  const reload = useCallback(() => setTick((n) => n + 1), [])

  useEffect(() => {
    let current = true
    fetcher()
      .then((data) => { if (current) setState({ data, error: null, loading: false }) })
      .catch((error: unknown) => { if (current) setState((s) => ({ data: s.data, error, loading: false })) })
    return () => { current = false }
    // eslint-disable-next-line react-hooks/exhaustive-deps -- « key » décide quand relire
  }, [key, tick])

  return { ...state, reload }
}
