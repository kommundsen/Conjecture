// Runs the built playground in Chrome, on a server that sends no special headers, like GitHub Pages.
// Usage: node browser-test.js <folder with the playground>. CHROME_PATH picks another browser.
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import http from 'node:http';
import path from 'node:path';
import { chromium } from 'playwright-core';

const root = path.resolve(process.argv[2] ?? '../../site/playground');
const types = {
    '.css': 'text/css', '.html': 'text/html', '.js': 'text/javascript', '.json': 'application/json',
    '.mjs': 'text/javascript', '.wasm': 'application/wasm',
};
const server = http.createServer(async (request, response) => {
    let file = path.join(root, decodeURIComponent(new URL(request.url, 'http://localhost').pathname));
    if (file.endsWith(path.sep)) {
        file += 'index.html';
    }
    try {
        const content = await readFile(file);
        response.writeHead(200, { 'content-type': types[path.extname(file)] ?? 'application/octet-stream' }).end(content);
    } catch {
        response.writeHead(404).end();
    }
});
await new Promise(resolve => server.listen(0, 'localhost', resolve));
const address = `http://localhost:${server.address().port}`;

const browser = await chromium.launch(
    process.env.CHROME_PATH ? { executablePath: process.env.CHROME_PATH } : { channel: 'chrome' });

async function open(url) {
    const page = await browser.newPage();
    page.setDefaultTimeout(60_000);
    page.on('pageerror', error => console.error('Error on the page:', error.message));
    await page.goto(address + url);
    await waitForStatus(page, /^Ready/);
    return page;
}

async function waitForStatus(page, pattern) {
    try {
        await page.waitForFunction(
            source => new RegExp(source).test(document.getElementById('status').textContent), pattern.source);
    } catch (error) {
        throw new Error(`Expected the status ${pattern}, but it is "${await page.textContent('#status')}"`, { cause: error });
    }
}

async function run(page, code) {
    if (code) {
        await page.fill('#code', code);
    }
    await page.click('#run');
    await waitForStatus(page, /^(Compiled|The code has errors|No methods|The run failed)/);
    return page.innerText('#results');
}

const tests = {
    async 'finds the bugs in the examples and shrinks them'() {
        const page = await open('/');
        assert.match(await run(page), /✗ Decoding_undoes_encoding[^]*Minimal counterexample:/);
        await page.selectOption('#example', { index: 1 });
        const numbers = await run(page);
        assert.match(numbers, /✓ Addition_is_commutative/);
        assert.match(numbers, /Minimal counterexample:\nlow = 1\b.*\nhigh = 2147483647\b/);
        assert.match(numbers, /Minimal counterexample:\nnumbers = \[1000\]/);

        // The last step is the smallest example, not one of the values tried to explain the failure.
        await page.locator('.shrink input').last().press('End');
        assert.equal(await page.locator('.step').last().innerText(), 'numbers = [1000]');
        await page.selectOption('#example', { index: 2 });
        assert.match(await run(page), /✗ Total_is_never_negative[^]*order = Order \{ Customer = ""/);
    },
    async 'shows compiler errors'() {
        const page = await open('/');
        assert.match(await run(page, 'class T\n{\n    int x = missing;\n}'), /^Line 3: .*\(CS0103\)$/);
    },
    async 'stops an endless loop'() {
        const page = await open('/');
        await page.fill('#code', 'public class T { [PropertyTest] public void Loops() { while (true) { } } }');
        await page.click('#run');
        await waitForStatus(page, /^Running Loops/);
        await page.click('#stop');
        await waitForStatus(page, /^Ready/);
        assert.match(await run(page, 'public class T { [PropertyTest] public bool Holds(int n) => n == n; }'), /✓ Holds/);
    },
    async 'finds a race condition with threads'() {
        const page = await open('/threads/');
        assert.match(await run(page), /✗ No_update_is_lost/);
        const code = await page.inputValue('#code');
        assert.match(await run(page, code.replace('count++;', 'Interlocked.Increment(ref count);')), /✓ No_update_is_lost/);
    },
};

try {
    for (const [name, test] of Object.entries(tests)) {
        await test();
        console.log(`✓ ${name}`);
    }
} finally {
    await browser.close();
    server.close();
}
