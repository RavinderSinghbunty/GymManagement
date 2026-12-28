import { useCallback, useEffect, useState } from 'react'
import { describeFailure, type ApiFailure } from '@/lib/api-failure'

export type ApiResource<T> = {
  data: T | null
  failure: ApiFailure | null
  reload: () => void
}

/** Loads one resource with its own failure state. `load` must be stable; nothing is requested until `id` is set. */
export function useApiResource<T>(load: (id: string) => Promise<T>, id: string | undefined): ApiResource<T> {
  const [state, setState] = useState<{ data: T | null; failure: ApiFailure | null }>({ data: null, failure: null })
  const [version, setVersion] = useState(0)

  useEffect(() => {
    if (!id) return
    let active = true
    load(id).then(
      (data) => {
        if (active) setState({ data, failure: null })
      },
      (cause: unknown) => {
        if (active) setState((current) => ({ data: current.data, failure: describeFailure(cause) }))
      },
    )
    return () => {
      active = false
    }
  }, [load, id, version])

  const reload = useCallback(() => {
    setState((current) => ({ ...current, failure: null }))
    setVersion((current) => current + 1)
  }, [])

  return { ...state, reload }
}
