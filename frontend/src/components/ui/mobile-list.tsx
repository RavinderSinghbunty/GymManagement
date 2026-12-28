import type { ReactNode } from 'react'
import { Button } from '@/components/ui/button'

export function MobileOnly({ children }: { children: ReactNode }) {
  return <div className="space-y-3 lg:hidden">{children}</div>
}

export function DesktopOnly({ children }: { children: ReactNode }) {
  return <div className="hidden lg:block">{children}</div>
}

export function DataCard({
  children,
  actions,
}: {
  children: ReactNode
  actions?: ReactNode
}) {
  return (
    <article className="rounded-2xl border border-border bg-card p-4">
      <div className="space-y-2">{children}</div>
      {actions && <div className="mt-3 flex flex-col gap-2 sm:flex-row sm:flex-wrap">{actions}</div>}
    </article>
  )
}

export function PaginationBar({
  page,
  totalPages,
  onPrevious,
  onNext,
}: {
  page: number
  totalPages: number
  onPrevious: () => void
  onNext: () => void
}) {
  return (
    <div className="flex items-center justify-between gap-2">
      <Button type="button" variant="outline" disabled={page <= 1} onClick={onPrevious}>
        Previous
      </Button>
      <span className="text-sm text-muted-foreground">
        Page {page} of {totalPages}
      </span>
      <Button type="button" variant="outline" disabled={page >= totalPages} onClick={onNext}>
        Next
      </Button>
    </div>
  )
}
