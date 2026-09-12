/* focus.nvm service worker: makes the app and its sounds work offline. Bump VERSION when files change. */
const VERSION = 'focus-nvm-v2';
const CORE = [
  './', './index.html', './manifest.webmanifest',
  './icons/icon-192.png', './icons/icon-512.png', './icons/apple-touch-icon.png', './icons/maskable-512.png',
  './audio/rain-light.wav', './audio/rain-medium.wav', './audio/rain-heavy.wav',
  './audio/chime-focus.wav', './audio/chime-break.wav', './audio/silence.wav'
];

self.addEventListener('install', (e) => {
  e.waitUntil((async () => {
    const cache = await caches.open(VERSION);
    await Promise.all(CORE.map(async (u) => {
      try { await cache.add(new Request(u, { cache: 'reload' })); } catch (err) { /* cached lazily later */ }
    }));
    await self.skipWaiting();
  })());
});

self.addEventListener('activate', (e) => {
  e.waitUntil((async () => {
    const keys = await caches.keys();
    await Promise.all(keys.filter((k) => k !== VERSION).map((k) => caches.delete(k)));
    await self.clients.claim();
  })());
});

self.addEventListener('fetch', (e) => {
  const req = e.request;
  if (req.method !== 'GET') return;
  let url;
  try { url = new URL(req.url); } catch (err) { return; }
  if (url.origin === self.location.origin) e.respondWith(sameOrigin(req, url));
});

async function sameOrigin(req, url) {
  const cache = await caches.open(VERSION);
  const range = req.headers.get('range');
  let cached = await cache.match(req, { ignoreSearch: true });
  if (!cached && req.mode === 'navigate') cached = await cache.match('./index.html');
  if (cached) return range ? rangeResponse(range, cached, url) : cached;
  try {
    const res = await fetch(req);
    if (range) {
      // Media players ask for byte ranges; fetch the whole file once so it is cached for offline use.
      cache.add(url.pathname + url.search).catch(() => {});
    } else if (res.ok && res.status === 200) {
      cache.put(req, res.clone());
    }
    return res;
  } catch (err) {
    if (req.mode === 'navigate') {
      const fallback = await cache.match('./index.html');
      if (fallback) return fallback;
    }
    return new Response('Offline', { status: 503, statusText: 'Offline' });
  }
}

async function rangeResponse(rangeHeader, cached, url) {
  const buf = await cached.arrayBuffer();
  const size = buf.byteLength;
  const m = /bytes=(\d*)-(\d*)/.exec(rangeHeader);
  let start = 0, end = size - 1;
  if (m) {
    if (m[1] === '' && m[2] !== '') start = Math.max(0, size - Number(m[2]));
    else { start = Number(m[1] || 0); if (m[2] !== '') end = Math.min(Number(m[2]), size - 1); }
  }
  if (start > end || start >= size) {
    return new Response(null, { status: 416, headers: { 'Content-Range': 'bytes */' + size } });
  }
  const type = cached.headers.get('Content-Type') || (url.pathname.endsWith('.wav') ? 'audio/wav' : 'application/octet-stream');
  const headers = new Headers({
    'Content-Type': type,
    'Content-Range': 'bytes ' + start + '-' + end + '/' + size,
    'Content-Length': String(end - start + 1),
    'Accept-Ranges': 'bytes'
  });
  return new Response(buf.slice(start, end + 1), { status: 206, statusText: 'Partial Content', headers });
}
