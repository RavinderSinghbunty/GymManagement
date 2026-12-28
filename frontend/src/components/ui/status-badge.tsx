import { Badge } from '@/components/ui/badge'

type StatusBadgeProps = {
  status: string
}

export function StatusBadge({ status }: StatusBadgeProps) {
  const normalized = status.toLowerCase()
  const variant =
    normalized.includes('inactive') ||
    normalized.includes('expired') ||
    normalized.includes('cancelled') ||
    normalized.includes('reversed') ||
    normalized.includes('unpaid')
      ? 'destructive'
      : normalized.includes('active') || normalized.includes('paid') || normalized.includes('checked')
        ? 'default'
        : 'secondary'

  return <Badge variant={variant}>{status}</Badge>
}
