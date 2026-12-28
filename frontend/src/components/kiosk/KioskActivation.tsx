import { useState, type FormEvent } from 'react'
import { ApiError } from '@/api/client'
import { activateKiosk, type KioskSession } from '@/api/kiosk'
import { Button } from '@/components/ui/button'
import { ErrorState } from '@/components/ui/feedback'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'

const codeLength = 12

export function KioskActivation({ onActivated }: { onActivated: (session: KioskSession) => void }) {
  const [code, setCode] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [submitting, setSubmitting] = useState(false)

  async function onSubmit(event: FormEvent) {
    event.preventDefault()
    if (submitting) return
    if (code.replace(/-/g, '').length !== codeLength) {
      setError('Enter the 12-character activation code.')
      return
    }

    setSubmitting(true)
    setError(null)
    try {
      onActivated(await activateKiosk(code))
    } catch (cause) {
      setError(describe(cause))
      setSubmitting(false)
    }
  }

  return (
    <form className="w-full max-w-lg space-y-5 text-left" onSubmit={(event) => void onSubmit(event)} noValidate>
      <div className="text-center">
        <h2 className="text-3xl font-semibold">Activate this tablet</h2>
        <p className="mt-2 text-lg text-muted-foreground">
          An administrator can create an activation code under Attendance Kiosks in the admin portal.
        </p>
      </div>
      <div className="space-y-2">
        <Label htmlFor="activationCode" className="text-base">
          Activation code
        </Label>
        <Input
          id="activationCode"
          className="h-16 text-center font-mono text-2xl tracking-widest uppercase md:text-2xl"
          value={code}
          onChange={(event) => setCode(formatCode(event.target.value))}
          placeholder="XXXX-XXXX-XXXX"
          autoComplete="off"
          autoCapitalize="characters"
          autoCorrect="off"
          spellCheck={false}
          enterKeyHint="done"
        />
      </div>
      {error && <ErrorState message={error} />}
      <Button type="submit" className="h-14 w-full text-lg" disabled={submitting}>
        {submitting ? 'Activating...' : 'Activate tablet'}
      </Button>
    </form>
  )
}

function formatCode(value: string) {
  const characters = value.toUpperCase().replace(/[^A-Z0-9]/g, '').slice(0, codeLength)
  return characters.match(/.{1,4}/g)?.join('-') ?? ''
}

function describe(cause: unknown) {
  if (cause instanceof ApiError) {
    if (cause.status === 401) return 'This code is incorrect, already used or expired. Ask an administrator for a new code.'
    if (cause.status === 429) return 'Too many attempts. Wait a few minutes and try again.'
    return 'The tablet could not be activated. Please try again.'
  }
  return 'Unable to connect. Check the internet connection and try again. If the code no longer works, ask for a new one.'
}
