// Marsa Client — minimal service worker
// الغرض: تمكين تثبيت التطبيق (PWA). لا يوجد تخزين مؤقت — الطلبات تمر للشبكة دائمًا
// حتى لا تظهر نسخ قديمة من الملفات أثناء التطوير.
self.addEventListener('install', () => self.skipWaiting());
self.addEventListener('activate', (event) => event.waitUntil(self.clients.claim()));

self.addEventListener('fetch', (event) => {
    if (event.request.method !== 'GET') return;

    // Only handle same-origin requests. Let the browser handle third-party
    // requests (e.g. Cloudflare Web Analytics) and API calls directly.
    const url = new URL(event.request.url);
    if (url.origin !== self.location.origin) return;
    if (url.pathname.startsWith('/api/')) return;

    event.respondWith(fetch(event.request));
});
