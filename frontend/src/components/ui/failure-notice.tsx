import { Button } from '@/components/ui/button'
import { ErrorState } from '@/components/ui/feedback'
import type { ApiFailure } from '@/lib/api-failure'

export function FailureNotice({ failure, onRetry }: { failure: ApiFailure; onRetry: () => void }) {
  return (
    <div className="space-y-3">
      <ErrorState message={failure.message} />
      {failure.kind === 'signedOut' ? (
        <Button asChild variant="outline">
          {/* A full page load makes the app check the session again. */}
          <a href="/admin/login">Sign in</a>
        </Button>
      ) : (
        failure.kind !== 'forbidden' && (
          <Button type="button" variant="outline" onClick={onRetry}>
            Try again
          </Button>
        )
      )}
    </div>
  )
}
