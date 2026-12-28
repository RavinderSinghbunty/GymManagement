import type { ReactNode } from 'react'
import { Button } from '@/components/ui/button'

type BottomSheetProps = {
  title: string
  open: boolean
  onClose: () => void
  children: ReactNode
}

export function BottomSheet({ title, open, onClose, children }: BottomSheetProps) {
  if (!open) return null

  return (
    <div className="fixed inset-0 z-50 lg:static lg:z-auto">
      <button
        type="button"
        className="absolute inset-0 bg-black/60 lg:hidden"
        aria-label="Close dialog"
        onClick={onClose}
      />
      <div
        role="dialog"
        aria-modal="true"
        aria-labelledby="bottom-sheet-title"
        className="absolute inset-x-0 bottom-0 max-h-[88svh] overflow-y-auto rounded-t-2xl border border-border bg-card p-4 pb-[calc(1rem+env(safe-area-inset-bottom))] lg:static lg:max-h-none lg:rounded-2xl lg:p-5"
      >
        <div className="mb-4 flex items-center justify-between gap-3">
          <h2 id="bottom-sheet-title" className="text-lg font-semibold">
            {title}
          </h2>
          <Button type="button" variant="outline" onClick={onClose}>
            Close
          </Button>
        </div>
        {children}
      </div>
    </div>
  )
}
