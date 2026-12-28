import { useEffect, useState } from 'react'
import { Navigate, Outlet } from 'react-router'
import { ApiError } from '@/api/client'
import { getDeviceSession } from '@/api/attendance'

export function RequireMemberDevice() {
  const [state, setState] = useState<'loading' | 'ready' | 'unauthorized'>('loading')

  useEffect(() => {
    getDeviceSession()
      .then(() => setState('ready'))
      .catch((cause: unknown) => {
        if (cause instanceof ApiError && cause.status === 401) {
          setState('unauthorized')
          return
        }
        setState('unauthorized')
      })
  }, [])

  if (state === 'loading') {
    return <p className="text-sm text-muted-foreground">Checking this device...</p>
  }

  if (state === 'unauthorized') {
    return <Navigate to="/member/attendance" replace />
  }

  return <Outlet />
}
