const CACHE_NAME = 'mb-flow-finance-shell-v3'
const APP_SHELL = [
  '/',
  '/manifest.webmanifest',
  '/pwa-icon.svg',
  '/pwa-icon-192.png',
  '/pwa-icon-512.png',
]

self.addEventListener('install', (event) => {
  event.waitUntil(caches.open(CACHE_NAME).then((cache) => cache.addAll(APP_SHELL)))
  self.skipWaiting()
})

self.addEventListener('activate', (event) => {
  event.waitUntil(
    caches.keys().then((keys) =>
      Promise.all(keys.filter((key) => key.startsWith('mb-flow-finance-') && key !== CACHE_NAME)
        .map((key) => caches.delete(key))),
    ),
  )
  self.clients.claim()
})

self.addEventListener('fetch', (event) => {
  const request = event.request
  const url = new URL(request.url)
  if (request.method !== 'GET' || url.origin !== self.location.origin || url.pathname.startsWith('/api/')) {
    return
  }

  if (request.mode === 'navigate') {
    event.respondWith(
      fetch(request).then((response) => {
        const copy = response.clone()
        void caches.open(CACHE_NAME).then((cache) => cache.put('/', copy))
        return response
      }).catch(async () => (await caches.match('/')) || Response.error()),
    )
    return
  }

  if (url.pathname.startsWith('/assets/')) {
    event.respondWith(
      caches.match(request, { ignoreVary: true }).then(async (cached) => {
        if (cached) return cached
        const response = await fetch(request)
        if (response.ok) {
          const copy = response.clone()
          void caches.open(CACHE_NAME).then((cache) => cache.put(request, copy))
        }
        return response
      }),
    )
  }
})

self.addEventListener('message', (event) => {
  if (event.data?.type !== 'PRECACHE_SHELL_ASSETS' || !Array.isArray(event.data.urls)) {
    return
  }

  const assetUrls = event.data.urls.filter((url) =>
    typeof url === 'string' && new URL(url, self.location.origin).origin === self.location.origin,
  )
  event.waitUntil(caches.open(CACHE_NAME).then((cache) => cache.addAll(assetUrls)))
})
