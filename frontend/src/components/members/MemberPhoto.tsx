import { useEffect, useState } from 'react'
import { UserRound } from 'lucide-react'
import { loadMemberPhoto, markMemberPhotoMissing } from '@/api/members'
import { cn } from '@/lib/utils'

type MemberPhotoProps = {
  memberId: string
  name: string
  hasPhoto: boolean
  size?: 'profile' | 'thumbnail'
}

type PhotoState = { status: 'loading' | 'missing' | 'failed' } | { status: 'ready'; url: string }

export function MemberPhoto({ memberId, name, hasPhoto, size = 'profile' }: MemberPhotoProps) {
  const [photo, setPhoto] = useState<PhotoState>({ status: 'loading' })
  const [attempt, setAttempt] = useState(0)
  const profile = size === 'profile'
  const frame = profile ? 'h-40 w-40 rounded-lg' : 'h-10 w-10 shrink-0 rounded-full'

  useEffect(() => {
    if (!hasPhoto) return
    let active = true
    let url: string | null = null
    loadMemberPhoto(memberId).then(
      (blob) => {
        if (!active) return
        if (!blob) {
          setPhoto({ status: 'missing' })
          return
        }
        url = URL.createObjectURL(blob)
        setPhoto({ status: 'ready', url })
      },
      () => {
        if (active) setPhoto({ status: 'failed' })
      },
    )
    return () => {
      active = false
      if (url) URL.revokeObjectURL(url)
    }
  }, [memberId, hasPhoto, attempt])

  if (hasPhoto && photo.status === 'ready') {
    return (
      <img
        src={photo.url}
        alt={name}
        className={cn(frame, 'object-cover')}
        onError={() => {
          markMemberPhotoMissing(memberId)
          setPhoto({ status: 'missing' })
        }}
      />
    )
  }

  if (hasPhoto && photo.status === 'loading') {
    return <div className={cn(frame, 'animate-pulse bg-muted')} role="status" aria-label="Loading photo" />
  }

  const failed = hasPhoto && photo.status === 'failed'
  const label = failed ? 'Photo could not be loaded' : 'No photo available'

  return (
    <div className="space-y-2">
      <div
        className={cn(frame, 'flex flex-col items-center justify-center gap-2 border border-border bg-muted text-muted-foreground')}
        role="img"
        aria-label={label}
      >
        <UserRound className={cn('text-primary', profile ? 'size-12' : 'size-5')} aria-hidden="true" />
        {profile && <span className="px-2 text-center text-xs">{label}</span>}
      </div>
      {profile && failed && (
        <button
          type="button"
          className="min-h-11 text-sm underline"
          onClick={() => {
            setPhoto({ status: 'loading' })
            setAttempt((current) => current + 1)
          }}
        >
          Retry photo
        </button>
      )}
    </div>
  )
}
