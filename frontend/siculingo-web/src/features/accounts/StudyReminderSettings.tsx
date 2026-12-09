import { useEffect, useState } from 'react'
import {
  ApiError,
  errorMessage,
  getStudyReminderSettings,
  saveStudyReminderSettings,
  type StudyReminderSettings as ReminderSettings,
} from '../../shared/api/accounts'

function applicationServerKey(encoded: string) {
  const base64 = encoded.replace(/-/g, '+').replace(/_/g, '/')
  return Uint8Array.from(atob(base64.padEnd(Math.ceil(base64.length / 4) * 4, '=')), char => char.charCodeAt(0))
}

type Preferences = ReminderSettings['preferences']

export default function StudyReminderSettings({ busy, onExpired }: { busy: boolean; onExpired: () => void }) {
  const [settings, setSettings] = useState<ReminderSettings | null>(null)
  const [registration, setRegistration] = useState<ServiceWorkerRegistration | null>(null)
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [notice, setNotice] = useState<string | null>(null)
  const supported = window.isSecureContext && 'serviceWorker' in navigator &&
    'PushManager' in window && 'Notification' in window

  useEffect(() => {
    const controller = new AbortController()
    getStudyReminderSettings(controller.signal).then(value => {
      if (controller.signal.aborted) return
      setSettings(value)
    }).catch((err: unknown) => {
      if (controller.signal.aborted) return
      if (err instanceof ApiError && err.status === 401) onExpired()
      else setError(errorMessage(err))
    })
    return () => controller.abort()
  }, [onExpired])

  useEffect(() => {
    if (!supported || !settings?.available) return
    let active = true
    navigator.serviceWorker.ready.then(worker => {
      if (active) setRegistration(worker)
    }).catch((err: unknown) => {
      if (active) setError(errorMessage(err))
    })
    return () => { active = false }
  }, [settings?.available, supported])

  async function save(preferences: Preferences, connect = false) {
    if (busy || saving) return
    setError(null)
    setNotice(null)
    setSaving(true)
    try {
      if (connect) {
        if (!registration || !settings?.vapidPublicKey)
          throw new Error('Il servizio notifiche non è ancora pronto. Ricarica la pagina e riprova.')
        if (Notification.permission === 'denied')
          throw new Error('Il browser ha bloccato le notifiche. Puoi sbloccarle nelle impostazioni del sito.')

        // Subscribe directly from the button gesture for browsers that require it.
        const subscription = await registration.pushManager.subscribe({
          userVisibleOnly: true,
          applicationServerKey: applicationServerKey(settings.vapidPublicKey),
        })
        const keys = subscription.toJSON().keys
        if (!keys?.p256dh || !keys.auth)
          throw new Error('Il browser non ha fornito le chiavi necessarie per le notifiche.')
        setSettings(await saveStudyReminderSettings({
          preferences,
          subscription: { endpoint: subscription.endpoint, p256dh: keys.p256dh, auth: keys.auth },
        }))
        setNotice('Questo dispositivo ora può ricevere i promemoria.')
      } else {
        setSettings(await saveStudyReminderSettings({ preferences, subscription: null }))
        setNotice(preferences.enabled ? 'Preferenze salvate.' : 'Promemoria disattivati.')
      }
    } catch (err: unknown) {
      if (err instanceof ApiError && err.status === 401) onExpired()
      else if (connect && supported && Notification.permission === 'denied')
        setError('Il browser ha bloccato le notifiche. Puoi sbloccarle nelle impostazioni del sito.')
      else setError(errorMessage(err))
    } finally {
      setSaving(false)
    }
  }

  const preferences = settings?.preferences
  const locked = busy || saving

  return (
    <section className="account-form-card" aria-labelledby="study-reminders-title">
      <h2 id="study-reminders-title">Promemoria di studio</h2>
      <p>Attivi di default, solo quando servono. Al massimo due avvisi silenziosi al giorno e nessuno se hai già studiato oggi.</p>
      {!settings && !error && <p role="status">Caricamento preferenze…</p>}
      {settings && preferences && (
        <>
          <label className="account-save-check settings-reminder-toggle">
            <input type="checkbox" role="switch" checked={preferences.enabled} disabled={locked}
              onChange={event => void save({ ...preferences, enabled: event.target.checked })} />
            <span>Ricevi promemoria di studio</span>
          </label>
          {preferences.enabled && (
            <>
              <label className="settings-reminder-label" htmlFor="study-reminder-schedule">Quando riceverli (ora italiana)</label>
              <select id="study-reminder-schedule" className="settings-privacy-select"
                value={preferences.midday ? preferences.evening ? 'both' : 'midday' : 'evening'} disabled={locked}
                onChange={event => {
                  const schedule = event.target.value
                  void save({ ...preferences, midday: schedule !== 'evening', evening: schedule !== 'midday' })
                }}>
                <option value="evening">Sera, 19:00–20:00 (massimo 1)</option>
                <option value="midday">Pausa pranzo, 13:00–14:00 (massimo 1)</option>
                <option value="both">Pausa pranzo e sera (massimo 2)</option>
              </select>
              <fieldset className="settings-reminder-types">
                <legend>Quali promemoria ricevere</legend>
                <label className="account-save-check">
                  <input type="checkbox" checked={preferences.streak}
                    disabled={locked || (preferences.streak && !preferences.practice)}
                    onChange={event => void save({ ...preferences, streak: event.target.checked })} />
                  <span>Serie a rischio</span>
                </label>
                <label className="account-save-check">
                  <input type="checkbox" checked={preferences.practice}
                    disabled={locked || (preferences.practice && !preferences.streak)}
                    onChange={event => void save({ ...preferences, practice: event.target.checked })} />
                  <span>Inviti a studiare o ripassare</span>
                </label>
                <small>Lascia almeno un tipo attivo, oppure disattiva tutti i promemoria sopra.</small>
              </fieldset>
              <div className="settings-reminder-delivery">
                {!settings.available ? <p>Il servizio di invio push non è ancora disponibile.</p>
                  : !supported ? <p>Questo browser non supporta le push qui. Su iPhone o iPad, apri Siculingo dalla schermata Home dopo averlo installato.</p>
                  : (
                    <>
                      <p>{settings.subscribed
                        ? 'Un dispositivo è collegato. Collegare questo dispositivo sostituisce quello precedente.'
                        : 'Per riceverli anche ad app chiusa, autorizza le notifiche su questo dispositivo.'}</p>
                      <button type="button" className="account-secondary settings-reminder-device"
                        disabled={locked || !registration} onClick={() => void save(preferences, true)}>
                        {settings.subscribed ? 'Usa questo dispositivo' : 'Consenti su questo dispositivo'}
                      </button>
                      {!registration && !error && <small role="status">Il browser sta preparando il servizio notifiche.</small>}
                    </>
                  )}
              </div>
            </>
          )}
        </>
      )}
      {error && <p className="account-error" role="alert">{error}</p>}
      {notice && <p className="account-notice" role="status">{notice}</p>}
    </section>
  )
}
