/* global self, caches */
// Retires the obsolete Flutter service worker that previously controlled `/`.
// The classic client's worker lives under `/old/` and has a separate scope.
self.addEventListener('install', () => self.skipWaiting());

self.addEventListener('activate', (event) => {
  event.waitUntil((async () => {
    const cacheNames = await caches.keys();
    await Promise.all(cacheNames
      .filter((cacheName) => cacheName.toLowerCase().includes('flutter'))
      .map((cacheName) => caches.delete(cacheName)));
    await self.registration.unregister();
    const windows = await self.clients.matchAll({ type: 'window' });
    await Promise.all(windows.map((client) => client.navigate(client.url)));
  })());
});
