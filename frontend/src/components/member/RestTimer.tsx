import { useEffect, useRef, useState } from 'react'
import { Button } from '@/components/ui/button'

type RestTimerProps = {
  defaultSeconds: number
}

export function RestTimer({ defaultSeconds }: RestTimerProps) {
  const [remaining, setRemaining] = useState(defaultSeconds)
  const [running, setRunning] = useState(false)
  const [finished, setFinished] = useState(false)
  const intervalRef = useRef<number | null>(null)

  useEffect(() => {
    setRemaining(defaultSeconds)
    setRunning(false)
    setFinished(false)
  }, [defaultSeconds])

  useEffect(() => {
    if (!running) {
      if (intervalRef.current) window.clearInterval(intervalRef.current)
      return
    }

    intervalRef.current = window.setInterval(() => {
      setRemaining((current) => {
        if (current <= 1) {
          setRunning(false)
          setFinished(true)
          return 0
        }
        return current - 1
      })
    }, 1000)

    return () => {
      if (intervalRef.current) window.clearInterval(intervalRef.current)
    }
  }, [running])

  if (defaultSeconds <= 0) {
    return <p className="text-sm text-muted-foreground">No rest period is prescribed for this exercise.</p>
  }

  return (
    <section className="space-y-3 rounded-2xl border border-border bg-card p-4" aria-labelledby="rest-timer-heading">
      <div className="flex items-center justify-between gap-3">
        <h2 id="rest-timer-heading" className="text-base font-semibold">
          Rest timer
        </h2>
        <p className={`text-2xl font-semibold ${finished ? 'text-primary' : ''}`} aria-live="polite">
          {finished ? 'Rest complete' : `${remaining}s`}
        </p>
      </div>
      <div className="grid grid-cols-2 gap-2 sm:grid-cols-4">
        <Button type="button" onClick={() => { setFinished(false); setRunning(true) }} disabled={running || remaining === 0}>
          Start
        </Button>
        <Button type="button" variant="outline" onClick={() => setRunning(false)} disabled={!running}>
          Pause
        </Button>
        <Button
          type="button"
          variant="outline"
          onClick={() => {
            setRunning(false)
            setFinished(false)
            setRemaining(defaultSeconds)
          }}
        >
          Reset
        </Button>
        <Button
          type="button"
          variant="ghost"
          onClick={() => {
            setRunning(false)
            setFinished(true)
            setRemaining(0)
          }}
        >
          Skip rest
        </Button>
      </div>
    </section>
  )
}
