// AgroScan Service Worker — network-first (sempre código novo; cache só como fallback offline)
const CACHE_NAME = 'agroscan-shell-v4';

self.addEventListener('install', () => { self.skipWaiting(); });

self.addEventListener('activate', event => {
    event.waitUntil(
        caches.keys()
            .then(keys => Promise.all(keys.filter(k => k !== CACHE_NAME).map(k => caches.delete(k))))
            .then(() => self.clients.claim())
    );
});

self.addEventListener('fetch', event => {
    const req = event.request;
    const url = new URL(req.url);

    if (req.method !== 'GET') return;
    if (url.origin !== self.location.origin) return;
    if (url.pathname.startsWith('/api/')) return;
    if (url.pathname.includes('browserLink') || url.pathname.startsWith('/_')) return;

    event.respondWith(
        fetch(req)
            .then(resp => {
                if (resp && resp.ok) {
                    const copia = resp.clone();
                    caches.open(CACHE_NAME).then(c => c.put(req, copia)).catch(() => { });
                }
                return resp;
            })
            .catch(async () => {
                const cached = await caches.match(req);
                return cached || new Response('Sem conexão.', { status: 503, headers: { 'Content-Type': 'text/plain; charset=utf-8' } });
            })
    );
});