// Browsers only share memory between threads on a page with the COOP and COEP headers.
// GitHub Pages can't send them, so a service worker adds them, from the second load on.
const status = document.getElementById('status');

if (crossOriginIsolated) {
    sessionStorage.removeItem('reloaded');
    await import('../playground.js');
} else if (!navigator.serviceWorker) {
    status.textContent = 'This browser blocks service workers, which threads need here.';
} else if (sessionStorage.getItem('reloaded')) {
    sessionStorage.removeItem('reloaded');
    status.textContent = 'This browser does not allow threads on this page.';
} else {
    const { promise: controlled, resolve } = Promise.withResolvers();
    navigator.serviceWorker.oncontrollerchange = resolve;
    await navigator.serviceWorker.register('service-worker.js');
    if (!navigator.serviceWorker.controller) {
        await controlled;
    }
    sessionStorage.setItem('reloaded', 'true');
    location.reload();
}
