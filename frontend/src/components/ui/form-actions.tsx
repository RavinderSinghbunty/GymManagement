import type { ReactNode } from 'react'

export function FormActions({
  children,
  inset = 'nav',
}: {
  children: ReactNode
  inset?: 'nav' | 'sheet'
}) {
  const sticky =
    inset === 'sheet'
      ? 'sticky bottom-0 z-20 -mx-4 mt-2 border-t border-border bg-card px-4 py-3 lg:static lg:mx-0 lg:border-0 lg:bg-transparent lg:p-0'
      : 'sticky bottom-[calc(4.75rem+env(safe-area-inset-bottom))] z-20 -mx-4 mt-2 border-t border-border bg-background px-4 py-3 lg:static lg:mx-0 lg:border-0 lg:bg-transparent lg:p-0'

  return (
    <>
      <div className={sticky}>
        <div className="flex flex-col gap-2 sm:flex-row sm:flex-wrap">{children}</div>
      </div>
      {inset === 'nav' && <div className="h-4 lg:hidden" aria-hidden />}
    </>
  )
}
