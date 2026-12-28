import { useCallback, useEffect, useRef, useState } from 'react'
import { createFrameReader, loadQrReader } from '@/lib/qr-reader'

export type CameraStatus = 'idle' | 'starting' | 'running' | 'failed'
export type CameraFailure = 'permission' | 'unavailable' | 'insecure' | 'reader'
export type CameraOption = { id: string; label: string }

// Which camera to use is a harmless device preference. No credential is ever kept in browser storage.
const cameraPreferenceKey = 'arya-kiosk-camera'
const scanIntervalMs = 150

/** Owns the camera stream and reports every QR code it sees while `scanning` is true. */
export function useQrCamera(scanning: boolean, onCode: (code: string) => void) {
  const videoRef = useRef<HTMLVideoElement>(null)
  const streamRef = useRef<MediaStream | null>(null)
  const runRef = useRef(0)
  const onCodeRef = useRef(onCode)
  const [status, setStatus] = useState<CameraStatus>('idle')
  const [failure, setFailure] = useState<CameraFailure | null>(null)
  const [cameras, setCameras] = useState<CameraOption[]>([])
  const [cameraId, setCameraId] = useState('')
  const [mirrored, setMirrored] = useState(false)

  useEffect(() => {
    onCodeRef.current = onCode
  })

  const release = useCallback(() => {
    // A new run number makes any start that is still waiting for the camera stop its own stream.
    runRef.current++
    streamRef.current?.getTracks().forEach((track) => track.stop())
    streamRef.current = null
    if (videoRef.current) videoRef.current.srcObject = null
  }, [])

  const start = useCallback(
    async (requestedId?: string) => {
      release()
      const run = runRef.current
      const fail = (reason: CameraFailure) => {
        if (run !== runRef.current) return
        release()
        setFailure(reason)
        setStatus('failed')
      }

      setFailure(null)
      setStatus('starting')
      // Browsers only offer the camera on HTTPS pages and on localhost.
      if (!navigator.mediaDevices?.getUserMedia) {
        fail('insecure')
        return
      }

      let stream: MediaStream
      try {
        stream = await openCamera(requestedId ?? localStorage.getItem(cameraPreferenceKey) ?? '')
      } catch (cause) {
        fail(isPermissionError(cause) ? 'permission' : 'unavailable')
        return
      }
      const [track] = stream.getVideoTracks()
      if (run !== runRef.current || !track) {
        stream.getTracks().forEach((item) => item.stop())
        fail('unavailable')
        return
      }
      streamRef.current = stream
      track.addEventListener('ended', () => fail('unavailable'))

      try {
        await loadQrReader()
      } catch {
        fail('reader')
        return
      }
      const video = videoRef.current
      if (run !== runRef.current || !video) return
      try {
        video.srcObject = stream
        await video.play()
      } catch {
        fail('unavailable')
        return
      }

      // Camera names are only available once permission has been given.
      const devices = await navigator.mediaDevices.enumerateDevices().catch(() => [])
      if (run !== runRef.current) return
      const settings = track.getSettings()
      setCameras(
        devices
          .filter((device) => device.kind === 'videoinput')
          .map((device, index) => ({ id: device.deviceId, label: device.label || `Camera ${index + 1}` })),
      )
      setCameraId(settings.deviceId ?? '')
      setMirrored(settings.facingMode ? settings.facingMode === 'user' : !/back|rear|environment/i.test(track.label))
      setStatus('running')
    },
    [release],
  )

  const selectCamera = useCallback(
    (id: string) => {
      localStorage.setItem(cameraPreferenceKey, id)
      void start(id)
    },
    [start],
  )

  useEffect(() => {
    let active = true
    // After a reload the tablet carries on by itself if the camera was already allowed.
    navigator.permissions
      ?.query({ name: 'camera' as PermissionName })
      .then((permission) => {
        if (active && permission.state === 'granted') void start()
      })
      .catch(() => undefined)
    return () => {
      active = false
      release()
    }
  }, [start, release])

  useEffect(() => {
    if (status !== 'running' && failure !== 'unavailable') return
    // Tablets often stop the camera while the screen is off.
    const onVisible = () => {
      const track = streamRef.current?.getVideoTracks()[0]
      if (document.visibilityState === 'visible' && (!track || track.readyState === 'ended' || track.muted)) void start()
    }
    document.addEventListener('visibilitychange', onVisible)
    return () => document.removeEventListener('visibilitychange', onVisible)
  }, [status, failure, start])

  useEffect(() => {
    const video = videoRef.current
    if (status !== 'running' || !scanning || !video) return
    const reader = createFrameReader(video)
    let active = true
    let timer = 0
    const tick = async () => {
      // A single unreadable frame is normal; the next one is tried.
      const code = await reader.read().catch(() => null)
      if (!active) return
      if (code) onCodeRef.current(code)
      timer = window.setTimeout(() => void tick(), scanIntervalMs)
    }
    void tick()
    return () => {
      active = false
      window.clearTimeout(timer)
      reader.dispose()
    }
  }, [status, scanning])

  return { videoRef, status, failure, cameras, cameraId, mirrored, start, selectCamera }
}

async function openCamera(deviceId: string) {
  const size = { width: { ideal: 1280 }, height: { ideal: 720 } }
  if (deviceId) {
    try {
      return await navigator.mediaDevices.getUserMedia({ audio: false, video: { ...size, deviceId: { exact: deviceId } } })
    } catch (cause) {
      // The remembered camera may have been unplugged or renamed.
      if (isPermissionError(cause)) throw cause
    }
  }
  return navigator.mediaDevices.getUserMedia({ audio: false, video: { ...size, facingMode: { ideal: 'environment' } } })
}

function isPermissionError(cause: unknown) {
  const name = (cause as { name?: string } | null)?.name
  return name === 'NotAllowedError' || name === 'SecurityError'
}
