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
        const smallest = {
            'Run-length encoding loses data': /text = "(.)[^\1]\1"/,
            'Numbers and their edge cases': /✓ Addition_is_commutative[^]*low = 1\b.*\nhigh = 2147483647\b[^]*numbers = \[1000\]/,
            'Your own types': /order = Order \{ Customer = ""/,
            'Splitting a bill': /totalCents = 1\b.*\npeople = 2\b/,
            'Dates and months': /day = 202\d-\d\d-(29|30|31)/,
            'JSON that loses data': /name = "".*\nx = (0\b.*\ny = -?1\b|-?1\b.*\ny = 0\b)/,
            'Text that matches a pattern': /(first|second) = "\d\d\.\d"/,
            'Values from your own strategy': /first = Meeting \{ Start = 1, End = 2 \}\nsecond = Meeting \{ Start = 0, End = 3 \}/,
            'Nested values': /Left = Number \{ Value = 0 \}, Right = /,
            'A sequence of commands': /(Enqueue \{ Item = 0 \}[^]*){3}Count is 0 instead of 3/,
            'Steering the search': /frequency = (3699[89]|3700[0-2])\b/,
        };
        const page = await open('/');
        const titles = await page.locator('#example option').allTextContents();
        assert.deepEqual(titles, Object.keys(smallest));
        for (const title of titles) {
            await page.selectOption('#example', title);
            const result = await run(page);
            assert.match(result, /^✗/m, title);
            assert.match(result, smallest[title], title);
        }
    },
    async 'steps through the shrinking'() {
        const page = await open('/');
        await run(page, 'public class T { [PropertyTest] public bool Small(List<int> numbers) => numbers.Sum(n => (long)n) < 1000; }');

        // The last step is the smallest example, not one of the values tried to explain the failure.
        await page.locator('.shrink input').press('End');
        assert.equal(await page.innerText('.step'), 'numbers = [1000]');
    },
    async 'tries the values in [Sample] first'() {
        const page = await open('/');
        const code = 'public class T { [PropertyTest] [Sample(42)] public bool Other(int n) => n != 42; }';
        assert.match(await run(page, code), /Explicit example failed:\n\s*n = 42/);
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
        await page.selectOption('#example', 'Random commands on two threads');
        assert.match(await run(page), /✗ Stock_is_thread_safe[^]*Two threads ran these commands/);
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
