import { useEffect, useState } from 'react'
import { getHealth, type HealthResponse } from '@/api/health'
import { Button } from '@/components/ui/button'
import {
  Card,
  CardContent,
  CardDescription,
  CardHeader,
  CardTitle,
} from '@/components/ui/card'

type LoadState = 'loading' | 'available' | 'unavailable'

export function HealthStatusCard() {
  const [state, setState] = useState<LoadState>('loading')
  const [health, setHealth] = useState<HealthResponse | null>(null)
  const [error, setError] = useState<string | null>(null)

  async function load(signal?: AbortSignal) {
    setState('loading')
    setError(null)
    try {
      const result = await getHealth(signal)
      setHealth(result)
      setState(result.status === 'Healthy' ? 'available' : 'unavailable')
    } catch (cause) {
      if (signal?.aborted) {
        return
      }
      setHealth(null)
      setState('unavailable')
      setError(cause instanceof Error ? cause.message : 'The API could not be reached.')
    }
  }

  useEffect(() => {
    const controller = new AbortController()
    void load(controller.signal)
    return () => controller.abort()
  }, [])

  return (
    <Card>
      <CardHeader>
        <CardTitle>Backend availability</CardTitle>
        <CardDescription>Calls GET /health on the local API.</CardDescription>
      </CardHeader>
      <CardContent className="space-y-4">
        <p className="text-sm">
          Status:{' '}
          <span className="font-medium">
            {state === 'loading' && 'Checking...'}
            {state === 'available' && 'Available'}
            {state === 'unavailable' && 'Unavailable'}
          </span>
        </p>
        {health && (
          <ul className="space-y-1 text-sm text-muted-foreground">
            {health.checks.map((check) => (
              <li key={check.name}>
                {check.name}: {check.status}
              </li>
            ))}
          </ul>
        )}
        {error && <p className="text-sm text-destructive">{error}</p>}
        <Button type="button" variant="outline" onClick={() => void load()}>
          Recheck
        </Button>
      </CardContent>
    </Card>
  )
}
