import { useEffect, useId, useState } from 'react'

interface BeforeInstallPromptEvent extends Event {
  prompt: () => Promise<void>
  userChoice: Promise<{ outcome: 'accepted' | 'dismissed' }>
}

function isStandalone() {
  return window.matchMedia('(display-mode: standalone)').matches ||
    ('standalone' in navigator && navigator.standalone === true)
}

function InstallInstructions() {
  const ios = /iPad|iPhone|iPod/.test(navigator.userAgent) ||
    (navigator.platform === 'MacIntel' && navigator.maxTouchPoints > 1)

  if (ios) {
    return <ol>
      <li>Apri Siculingo in Safari e tocca <strong>Condividi</strong>. Se non lo vedi, cercalo nel menu <strong>Altro</strong>.</li>
      <li>Scegli <strong>Aggiungi alla schermata Home</strong>.</li>
      <li>Attiva <strong>Apri come app web</strong>, se disponibile, e tocca <strong>Aggiungi</strong>.</li>
    </ol>
  }

  if (/Android/.test(navigator.userAgent)) {
    return <ol>
      <li>Apri Siculingo in Chrome e tocca il menu <strong>⋮</strong>.</li>
      <li>Scegli <strong>Installa app</strong> o <strong>Aggiungi alla schermata Home</strong> e conferma l’installazione.</li>
    </ol>
  }

  return <ol>
    <li>In Chrome o Edge, usa l’icona di installazione nella barra degli indirizzi o cerca <strong>Installa</strong> o <strong>App</strong> nel menu. Se usi Safari su Mac, scegli <strong>File → Aggiungi al Dock</strong>.</li>
    <li>Conferma nel browser per aprire Siculingo come app.</li>
  </ol>
}

export default function InstallAppBanner({ visible }: { visible: boolean }) {
  const headingId = useId()
  const guideId = useId()
  const [prompt, setPrompt] = useState<BeforeInstallPromptEvent | null>(null)
  const [installed, setInstalled] = useState(isStandalone)
  const [dismissed, setDismissed] = useState(false)
  const [installing, setInstalling] = useState(false)
  const [showGuide, setShowGuide] = useState(false)
  const [promptFailed, setPromptFailed] = useState(false)

  useEffect(() => {
    function capturePrompt(event: Event) {
      event.preventDefault()
      setPrompt(event as BeforeInstallPromptEvent)
    }

    function markInstalled() {
      setInstalled(true)
      setPrompt(null)
    }

    window.addEventListener('beforeinstallprompt', capturePrompt)
    window.addEventListener('appinstalled', markInstalled)
    return () => {
      window.removeEventListener('beforeinstallprompt', capturePrompt)
      window.removeEventListener('appinstalled', markInstalled)
    }
  }, [])

  async function install() {
    if (installing) return
    if (!prompt) {
      setShowGuide(value => !value)
      return
    }

    setInstalling(true)
    setPrompt(null)
    setPromptFailed(false)
    try {
      await prompt.prompt()
      const { outcome } = await prompt.userChoice
      if (outcome === 'accepted') setInstalled(true)
    } catch (error) {
      console.warn('Impossibile aprire la procedura di installazione del browser.', error)
      setPromptFailed(true)
      setShowGuide(true)
    } finally {
      setInstalling(false)
    }
  }

  if (!visible || !window.isSecureContext || installed || dismissed) return null

  return (
    <aside className="app-install-banner" aria-labelledby={headingId}>
      <img className="app-install-icon" src="/assets/pwa/icon-192.png" alt="" width="48" height="48" />
      <div>
        <h2 id={headingId}>Porta Siculingo con te</h2>
        <p>Installalo per aprirlo dalla schermata Home o dal menu delle app, senza passare dallo store.</p>
      </div>
      <button type="button" className="account-primary app-install-action" disabled={installing}
        aria-expanded={!prompt && !installing ? showGuide : undefined}
        aria-controls={!prompt && !installing ? guideId : undefined}
        onClick={() => void install()}>
        {installing ? 'Installazione…' : 'Installa Siculingo'}
      </button>
      <button type="button" className="app-install-dismiss" aria-label="Chiudi invito a installare Siculingo"
        disabled={installing} onClick={() => setDismissed(true)}>
        ×
      </button>
      <div id={guideId} className="app-install-guide" hidden={!showGuide}>
        {promptFailed && <p role="status">Non siamo riusciti ad aprire l’installazione automatica. Puoi installare Siculingo dal menu del browser:</p>}
        <InstallInstructions />
      </div>
    </aside>
  )
}
