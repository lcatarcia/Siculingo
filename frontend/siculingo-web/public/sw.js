const CACHE_NAME = 'siculingo-static-v1'
const PRECACHE_URLS = [
  '/manifest.webmanifest',
  '/assets/brand/siculingo-logo.png',
  '/assets/mascot/ficodi-front.png',
  '/assets/pwa/icon-192.png',
  '/assets/pwa/icon-512.png',
]

self.addEventListener('install', event => {
  event.waitUntil(
    caches
      .open(CACHE_NAME)
      .then(cache => cache.addAll(PRECACHE_URLS))
      .then(() => self.skipWaiting()),
  )
})

self.addEventListener('activate', event => {
  event.waitUntil(
    caches
      .keys()
      .then(keys => Promise.all(keys.filter(key => key !== CACHE_NAME).map(key => caches.delete(key))))
      .then(() => self.clients.claim()),
  )
})

self.addEventListener('push', event => {
  const kind = event.data?.text()
  const body = kind === 'streak'
    ? 'Una tappa oggi per tenere viva la tua serie. Ti aspetta Ficodì!'
    : kind === 'study'
      ? 'Hai qualche minuto? Fai una tappa con Ficodì.'
      : kind === 'practice'
        ? 'Ti va un ripasso? Bastano pochi minuti per ritrovare il ritmo.'
        : null
  if (!body) return
  event.waitUntil(self.registration.showNotification('Siculingo', {
    body,
    icon: '/assets/pwa/icon-192.png',
    tag: 'siculingo-study',
    silent: true,
  }))
})

self.addEventListener('notificationclick', event => {
  if (event.notification.tag !== 'siculingo-study') return
  event.notification.close()
  event.waitUntil((async () => {
    const windows = await self.clients.matchAll({ type: 'window', includeUncontrolled: true })
    const app = windows.find(client => new URL(client.url).origin === self.location.origin)
    if (app) await app.focus()
    else await self.clients.openWindow('/')
  })())
})

self.addEventListener('fetch', event => {
  const { request } = event
  if (request.method !== 'GET') return

  const url = new URL(request.url)
  if (url.origin !== self.location.origin) return

  // Never cache API, health checks, OpenAPI, or Vite dev-server module endpoints
  if (
    url.pathname.startsWith('/api/') ||
    url.pathname.startsWith('/health/') ||
    url.pathname.startsWith('/openapi/') ||
    url.pathname.startsWith('/@') ||
    url.pathname.startsWith('/src/') ||
    url.pathname.startsWith('/node_modules/')
  ) {
    return
  }

  // Static public assets (/assets/*, manifest, built hashed /assets/* bundles): stale-while-revalidate
  if (url.pathname.startsWith('/assets/') || url.pathname === '/manifest.webmanifest') {
    event.respondWith(
      caches.open(CACHE_NAME).then(async cache => {
        const cached = await cache.match(request)
        const networkPromise = fetch(request)
          .then(response => {
            if (response.ok && response.type === 'basic') {
              void cache.put(request, response.clone())
            }
            return response
          })
          .catch(() => cached)

        return cached || (await networkPromise) || Response.error()
      }),
    )
  }
})
