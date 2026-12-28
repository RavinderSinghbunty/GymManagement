type BrandLogoProps = {
  className?: string
  compact?: boolean
}

export function BrandLogo({ className, compact = false }: BrandLogoProps) {
  return (
    <img
      src="/brand/arya-fitness-logo.webp"
      alt="ARYA FITNESS"
      className={className ?? (compact ? 'h-10 w-auto' : 'h-14 w-auto')}
    />
  )
}
