// Adds the headers that threads need. Only sees the pages in this folder and what they load.
addEventListener('install', () => skipWaiting());
addEventListener('activate', event => event.waitUntil(clients.claim()));
addEventListener('fetch', event => {
    const { request } = event;
    if (new URL(request.url).origin === location.origin) {
        event.respondWith(isolate(request));
    }
});

async function isolate(request) {
    const response = await fetch(request);
    if (response.type === 'opaqueredirect' || response.status === 304) {
        return response;
    }
    const headers = new Headers(response.headers);
    headers.set('Cross-Origin-Opener-Policy', 'same-origin');
    headers.set('Cross-Origin-Embedder-Policy', 'require-corp');
    headers.set('Cross-Origin-Resource-Policy', 'same-origin');
    return new Response(response.body, { status: response.status, statusText: response.statusText, headers });
}
