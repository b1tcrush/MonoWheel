// Offline support: use the network when possible, otherwise the saved copy
const NAME='monowheel-v1',FILES=['./','index.html','app.js','manifest.webmanifest','icon-180.png','icon-512.png'];
self.addEventListener('install',e=>e.waitUntil(caches.open(NAME).then(c=>c.addAll(FILES))));
self.addEventListener('fetch',e=>{if(e.request.method!=='GET')return;e.respondWith(fetch(e.request).then(r=>{if(r.ok){const copy=r.clone();caches.open(NAME).then(c=>c.put(e.request,copy))}return r}).catch(()=>caches.match(e.request)))});
