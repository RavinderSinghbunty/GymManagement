type FeedbackProps = {
  message: string
}

export function LoadingState({ message }: FeedbackProps) {
  return (
    <div className="space-y-3" role="status" aria-live="polite">
      <p className="text-sm text-muted-foreground">{message}</p>
      <div className="h-24 animate-pulse rounded-2xl bg-card" />
      <div className="h-24 animate-pulse rounded-2xl bg-card" />
    </div>
  )
}

export function EmptyState({ message }: FeedbackProps) {
  return (
    <div className="rounded-2xl border border-dashed border-border bg-card px-4 py-8 text-center text-sm text-muted-foreground">
      {message}
    </div>
  )
}

export function ErrorState({ message }: FeedbackProps) {
  return (
    <p className="rounded-xl border border-destructive/40 bg-destructive/10 px-3 py-3 text-sm text-destructive" role="alert">
      {message}
    </p>
  )
}

export function SuccessState({ message }: FeedbackProps) {
  return (
    <p className="rounded-xl border border-success/40 bg-success/10 px-3 py-3 text-sm font-medium text-success" role="status">
      {message}
    </p>
  )
}
