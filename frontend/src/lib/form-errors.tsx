import { ApiError } from '@/api/client'

export function collectApiFieldErrors(cause: unknown): Record<string, string> {
  if (!(cause instanceof ApiError) || !cause.details || typeof cause.details !== 'object') {
    return {}
  }

  const errors = (cause.details as { errors?: Record<string, string[] | string> }).errors
  if (!errors) return {}

  return Object.fromEntries(
    Object.entries(errors).map(([key, value]) => [
      key.replace(/\[(\d+)\]/g, '.$1'),
      Array.isArray(value) ? value[0] ?? '' : String(value),
    ]),
  )
}

export function FieldError({ message }: { message?: string }) {
  if (!message) return null
  return <p className="text-sm text-destructive">{message}</p>
}

export function ValidationSummary({ errors }: { errors: Record<string, string> }) {
  const messages = Object.values(errors).filter(Boolean)
  if (messages.length === 0) return null

  return (
    <div className="rounded-xl border border-destructive/40 bg-destructive/10 px-3 py-3 text-sm text-destructive" role="alert">
      <p className="font-medium">Please correct the highlighted fields.</p>
      {messages.length > 1 && (
        <ul className="mt-2 list-disc space-y-1 pl-5">
          {messages.map((message) => (
            <li key={message}>{message}</li>
          ))}
        </ul>
      )}
    </div>
  )
}
