import { useEffect, useState } from 'react'
import { acknowledgeMyReports, ApiError, myReports, type MyReport } from '../../shared/api/accounts'

function outcomeLabel(status: string): string {
  return status === 'resolved'
    ? 'è stata presa in carico dalla redazione.'
    : 'è stata valutata: nessuna modifica necessaria.'
}

export default function ReportFeedbackBanner({ onExpired }: { onExpired: () => void }) {
  const [reports, setReports] = useState<MyReport[]>([])
  const [dismissing, setDismissing] = useState(false)

  useEffect(() => {
    const controller = new AbortController()
    myReports(controller.signal)
      .then(items => {
        if (!controller.signal.aborted) setReports(items.filter(item => item.needsAcknowledgement))
      })
      .catch((err: unknown) => {
        if (controller.signal.aborted) return
        if (err instanceof ApiError && err.status === 401) onExpired()
      })
    return () => controller.abort()
  }, [onExpired])

  if (reports.length === 0) return null

  async function dismiss() {
    setDismissing(true)
    try {
      await acknowledgeMyReports(reports.map(report => report.id))
      setReports([])
    } catch (err: unknown) {
      if (err instanceof ApiError && err.status === 401) onExpired()
    } finally {
      setDismissing(false)
    }
  }

  return (
    <aside className="report-feedback-banner" role="status">
      <div>
        <span className="account-eyebrow">GRAZIE PER LA SEGNALAZIONE</span>
        <ul>
          {reports.map(report => (
            <li key={report.id}>
              <strong>{report.lessonTitle ?? 'Esercizio'}</strong>: la tua segnalazione {outcomeLabel(report.status)}
              {report.resolutionNote && <small>«{report.resolutionNote}»</small>}
            </li>
          ))}
        </ul>
      </div>
      <button type="button" className="account-secondary" disabled={dismissing} onClick={() => void dismiss()}>
        Ho capito
      </button>
    </aside>
  )
}
