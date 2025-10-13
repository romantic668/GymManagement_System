// Service Worker — GymMS v4
const VERSION = 'v4';
const CORE = `gymms-core-${VERSION}`;
const STATIC = `gymms-static-${VERSION}`;
const IMAGE = `gymms-img-${VERSION}`;
const OFFLINE_URL = '/offline.html';

const CORE_ASSETS = [
  '/',
  OFFLINE_URL,
  '/manifest.webmanifest',
  '/icons/icon-192.png',
  '/icons/icon-512.png'
];

self.addEventListener('install', (event) => {
  event.waitUntil((async () => {
    const cache = await caches.open(CORE);
    await cache.addAll(CORE_ASSETS);
  })());
  self.skipWaiting();
});

self.addEventListener('activate', (event) => {
  event.waitUntil((async () => {
    const keys = await caches.keys();
    await Promise.all(keys.map(k => k.endsWith(VERSION) ? Promise.resolve() : caches.delete(k)));
  })());
  self.clients.claim();
  if (self.registration.navigationPreload) self.registration.navigationPreload.enable();
});

async function swr(request) {
  const cache = await caches.open(STATIC);
  const cached = await cache.match(request);
  const fetchPromise = fetch(request).then((res) => {
    cache.put(request, res.clone());
    return res;
  }).catch(() => cached);
  return cached || fetchPromise;
}

async function cacheImage(request) {
  const cache = await caches.open(IMAGE);
  const hit = await cache.match(request);
  if (hit) return hit;
  try {
    const res = await fetch(request);
    cache.put(request, res.clone());
    const keys = await cache.keys();
    if (keys.length > 100) await cache.delete(keys[0]);
    return res;
  } catch (e) {
    return caches.match('/icons/icon-192.png');
  }
}

self.addEventListener('fetch', (event) => {
  const req = event.request;
  if (req.method !== 'GET') return;

  const isNav = req.mode === 'navigate' || (req.destination === '' && req.headers.get('accept')?.includes('text/html'));
  if (isNav) {
    event.respondWith((async () => {
      try {
        const preload = await event.preloadResponse;
        if (preload) return preload;
        const net = await fetch(req);
        const cache = await caches.open(CORE);
        cache.put(req, net.clone());
        return net;
      } catch {
        const cached = await caches.match(req);
        return cached || caches.match(OFFLINE_URL);
      }
    })());
    return;
  }

  if (['style','script','worker'].includes(req.destination)) { event.respondWith(swr(req)); return; }
  if (req.destination === 'image') { event.respondWith(cacheImage(req)); return; }

  event.respondWith(caches.match(req).then(hit => hit || fetch(req).then(res => {
    caches.open(STATIC).then(c => c.put(req, res.clone()));
    return res;
  }).catch(() => hit)));
});
