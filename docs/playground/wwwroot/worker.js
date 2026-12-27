// Runs .NET outside the page's own thread, so that a slow property can't freeze the page.
import { startEngine } from './engine.js';

try {
    const engine = await startEngine(
        new URL('./_framework/', import.meta.url),
        (loaded, total) => postMessage({ progress: [loaded, total] }));

    // Not earlier: .NET never finishes loading in a worker that already has a message handler.
    onmessage = async ({ data: { id, method, argument } }) => {
        try {
            postMessage({ id, result: await engine[method](argument) });
        } catch (error) {
            postMessage({ id, error: String(error) });
        }
    };
    postMessage({ ready: true });
} catch (error) {
    postMessage({ failed: String(error) });
}
