import { useEffect, useRef, useState } from 'react'
import { pronunciationFeatures } from './pronunciationFeatures'

type Capture = {
  stream?: MediaStream
  recorder?: MediaRecorder
  timer?: number
}

function release(capture: Capture) {
  window.clearTimeout(capture.timer)
  if (capture.recorder) {
    capture.recorder.ondataavailable = null
    capture.recorder.onstop = null
    capture.recorder.onerror = null
    if (capture.recorder.state !== 'inactive') capture.recorder.stop()
  }
  capture.stream?.getTracks().forEach(track => track.stop())
}

export default function PronunciationPractice({ disabled, experimental, onWritten, onReadyChange }: {
  disabled: boolean
  experimental: boolean
  onWritten: () => void
  onReadyChange: (recording: { features?: number[][] } | null) => void
}) {
  const [status, setStatus] = useState<'idle' | 'requesting' | 'recording' | 'finishing'>('idle')
  const [audioUrl, setAudioUrl] = useState<string | null>(null)
  const [error, setError] = useState<string | null>(null)
  const active = useRef<Capture | null>(null)
  const recordingUrl = useRef<string | null>(null)

  function discardAudio() {
    if (recordingUrl.current) URL.revokeObjectURL(recordingUrl.current)
    recordingUrl.current = null
  }

  function cancelCapture() {
    if (active.current) release(active.current)
    active.current = null
  }

  useEffect(() => {
    function onPageHide() {
      cancelCapture()
      discardAudio()
      setAudioUrl(null)
      setStatus('idle')
      onReadyChange(null)
    }
    window.addEventListener('pagehide', onPageHide)
    return () => {
      window.removeEventListener('pagehide', onPageHide)
      cancelCapture()
      discardAudio()
    }
  }, [onReadyChange])

  function stopRecording() {
    const recorder = active.current?.recorder
    if (recorder?.state !== 'recording') return
    window.clearTimeout(active.current?.timer)
    setStatus('finishing')
    recorder.stop()
    active.current?.stream?.getTracks().forEach(track => track.stop())
  }

  async function record() {
    if (active.current) return
    setError(null)
    if (!window.isSecureContext || !navigator.mediaDevices?.getUserMedia || typeof MediaRecorder === 'undefined') {
      setError('Questo browser non permette di registrare. Puoi usare la prova scritta.')
      return
    }
    discardAudio()
    setAudioUrl(null)
    onReadyChange(null)
    const capture: Capture = {}
    active.current = capture
    setStatus('requesting')

    function fail(message: string) {
      if (active.current !== capture) return
      cancelCapture()
      setStatus('idle')
      setError(message)
    }

    try {
      const stream = await navigator.mediaDevices.getUserMedia({ audio: true })
      if (active.current !== capture) {
        stream.getTracks().forEach(track => track.stop())
        return
      }
      capture.stream = stream
      const recorder = new MediaRecorder(stream)
      capture.recorder = recorder
      const chunks: Blob[] = []
      recorder.ondataavailable = event => {
        if (event.data.size) chunks.push(event.data)
      }
      recorder.onerror = () => fail('La registrazione si è interrotta. Riprova o passa alla prova scritta.')
      recorder.onstop = async () => {
        if (active.current !== capture) return
        if (!chunks.length) {
          fail('Non è stato registrato audio. Riprova o passa alla prova scritta.')
          return
        }
        const blob = new Blob(chunks, { type: recorder.mimeType || chunks[0].type })
        let recording: { features?: number[][] } = {}
        if (experimental) {
          try {
            const features = await pronunciationFeatures(blob)
            if (!features) {
              fail('Non ho capito bene, riprova. Non hai perso cuori.')
              return
            }
            recording = { features }
          } catch {
            fail('Non riesco ad analizzare la registrazione. Riprova o passa alla prova scritta.')
            return
          }
        }
        if (active.current !== capture) return
        cancelCapture()
        const url = URL.createObjectURL(blob)
        recordingUrl.current = url
        setAudioUrl(url)
        onReadyChange(recording)
        setStatus('idle')
      }
      recorder.start()
      capture.timer = window.setTimeout(stopRecording, 10_000)
      setStatus('recording')
    } catch (reason: unknown) {
      fail(reason instanceof DOMException && reason.name === 'NotAllowedError'
        ? 'Accesso al microfono non consentito. Puoi usare la prova scritta.'
        : 'Microfono non disponibile. Riprova o passa alla prova scritta.')
    }
  }

  function switchToWritten() {
    cancelCapture()
    discardAudio()
    onReadyChange(null)
    onWritten()
  }

  return (
    <>
      <p className="lesson-objective-hint">{experimental
        ? 'Valutazione sperimentale: una risposta corretta vale XP nel percorso, un errore può costare un cuore. Con Controlla invii solo misure acustiche al server Siculingo: non vengono conservate. L’audio resta nel browser.'
        : "Senza voto. L'audio resta nel browser: non viene inviato né salvato."}</p>
      <div className="lesson-summary-actions">
        {status === 'recording'
          ? <button type="button" className="account-primary" disabled={disabled} onClick={stopRecording}>Ferma registrazione</button>
          : <button type="button" className="account-primary" disabled={disabled || status !== 'idle'} onClick={() => void record()}>
              {audioUrl ? 'Registra di nuovo' : 'Registra'}
            </button>}
        <button type="button" className="account-secondary" disabled={disabled} onClick={switchToWritten}>Al momento non posso parlare</button>
      </div>
      {status !== 'idle' && <p role="status">{status === 'requesting'
        ? 'In attesa del permesso per il microfono…'
        : status === 'recording' ? 'Registrazione in corso (massimo 10 secondi).' : 'Preparazione del riascolto…'}</p>}
      {error && <p className="account-error" role="alert">{error}</p>}
      {audioUrl && <audio className="pronunciation-audio" controls preload="auto" src={audioUrl} aria-label="Riascolta la registrazione"
        onError={() => {
          discardAudio()
          setAudioUrl(null)
          onReadyChange(null)
          setError('Impossibile riascoltare la registrazione. Riprova o passa alla prova scritta.')
        }} />}
    </>
  )
}
