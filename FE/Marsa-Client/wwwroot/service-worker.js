// Marsa Client — minimal service worker
// الغرض: تمكين تثبيت التطبيق (PWA). لا يوجد تخزين مؤقت — الطلبات تمر للشبكة دائمًا
// حتى لا تظهر نسخ قديمة من الملفات أثناء التطوير.
self.addEventListener('install', () => self.skipWaiting());
self.addEventListener('activate', (event) => event.waitUntil(self.clients.claim()));

self.addEventListener('fetch', (event) => {
    if (event.request.method !== 'GET') return;
    event.respondWith(fetch(event.request));
});
