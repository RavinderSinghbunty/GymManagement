import { prepareZXingModule, purgeZXingModule, readBarcodes } from 'zxing-wasm/reader'
import wasmUrl from 'zxing-wasm/reader/zxing_reader.wasm?url'

const maxFrameSize = 800

// Without this the library would download its decoder from a public CDN.
const overrides = { locateFile: (file: string, prefix: string) => (file.endsWith('.wasm') ? wasmUrl : prefix + file) }

/** Loads the decoder that is bundled with this site. */
export async function loadQrReader() {
  try {
    await prepareZXingModule({ overrides, fireImmediately: true })
  } catch (cause) {
    // The library remembers a failed download, which would make every retry fail too.
    purgeZXingModule()
    throw cause
  }
}

/** Reads frames from a playing video. Each frame overwrites the previous one in memory and is never stored or sent. */
export function createFrameReader(video: HTMLVideoElement) {
  const canvas = document.createElement('canvas')
  const context = canvas.getContext('2d', { willReadFrequently: true })

  return {
    async read(): Promise<string | null> {
      if (!context || !video.videoWidth || video.readyState < HTMLMediaElement.HAVE_CURRENT_DATA) return null
      const scale = Math.min(1, maxFrameSize / Math.max(video.videoWidth, video.videoHeight))
      const width = Math.round(video.videoWidth * scale)
      const height = Math.round(video.videoHeight * scale)
      if (canvas.width !== width) canvas.width = width
      if (canvas.height !== height) canvas.height = height
      context.drawImage(video, 0, 0, width, height)
      const [code] = await readBarcodes(context.getImageData(0, 0, width, height), {
        formats: ['QRCode'],
        maxNumberOfSymbols: 1,
        textMode: 'Plain',
      })
      return code?.isValid ? code.text : null
    },
    dispose() {
      canvas.width = 0
      canvas.height = 0
    },
  }
}
