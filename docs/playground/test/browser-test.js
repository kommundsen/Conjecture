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

// Returns the whole result, also what is behind "Test output".
async function run(page, code) {
    if (code) {
        await page.fill('#code', code);
    }
    await page.click('#run');
    await waitForStatus(page, /^(Compiled|The code has errors|No methods|The run failed)/);
    await page.evaluate(() => document.querySelectorAll('#results details').forEach(details => details.open = true));
    return page.innerText('#results');
}

const tests = {
    async 'finds the bugs in the examples and shrinks them'() {
        const smallest = {
            'Run-length encoding loses data': /text = "(.)(?!\1).\1"/u,
            'Numbers and their edge cases': /✓ Addition_is_commutative[^]*low = 1\b.*\nhigh = 2147483647\b[^]*numbers = \[1000\]/,
            'Your own types': /order = Order \{ Customer = ""/,
            'Splitting a bill': /totalCents = 1\b.*\npeople = 2\b/,
            'Dates and months': /day = 202\d-\d\d-(29|30|31)/,
            'JSON that loses data': /name = "".*\nx = (0\b.*\ny = -?1\b|-?1\b.*\ny = 0\b)/,
            'Text that matches a pattern': /(first|second) = "\d\d\.\d"/,
            'Values from your own strategy': /first = Meeting \{ Start = 1, End = 2 \}.*\nsecond = Meeting \{ Start = 0, End = 3 \}/,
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
    async 'has suggestions that work'() {
        const page = await open('/');
        const follow = async (title, ...changes) => {
            await page.selectOption('#example', title);
            let code = await page.inputValue('#code');
            for (const [from, to] of changes) {
                assert.ok(code.includes(from), `${title}: ${from}`);
                code = code.replaceAll(from, to);
            }
            return run(page, code);
        };
        const passes = async (...args) => assert.doesNotMatch(await follow(...args), /✗/, args[0]);

        await passes('Run-length encoding loses data',
            ['runs.FindIndex(run => run.Letter == letter)', 'runs.Count > 0 && runs[^1].Letter == letter ? runs.Count - 1 : -1']);
        const middle = '(low + high) / 2';
        assert.match(await follow('Numbers and their edge cases', [middle, 'low + (high - low) / 2']), /✗ Middle_is_between/);
        assert.match(await follow('Numbers and their edge cases', [middle, '(int)(((long)low + high) / 2)']), /✓ Middle_is_between/);
        await passes('Your own types', ['decimal Price', '[property: StrategyRange(0, 1000)] decimal Price']);
        await passes('Splitting a bill',
            ['Enumerable.Repeat(totalCents / people, people)', 'Enumerable.Range(0, people).Select(i => (totalCents + i) / people)']);
        await passes('Dates and months', ['return day', 'Property.Assume(day.Day <= 28);\nreturn day']);
        await passes('JSON that loses data',
            ['Serialize(pin)', 'Serialize(pin, new JsonSerializerOptions { IncludeFields = true })'],
            ['(json)', '(json, new JsonSerializerOptions { IncludeFields = true })']);
        await passes('Text that matches a pattern', ['CompareOrdinal(first, second)', 'CompareOrdinal(first.PadLeft(4), second.PadLeft(4))']);
        await passes('Values from your own strategy',
            ['Contains(first, second.Start) || Contains(first, second.End - 1)', 'first.Start < second.End && second.Start < first.End']);
        await passes('Nested values', ['Simplify(right), // Bug: should be 0', 'new Number(0),']);
        await passes('A sequence of commands', ['new int[Capacity]', 'new int[Capacity + 1]']);
    },
    async 'says what a result means'() {
        const page = await open('/');
        const result = await run(page);
        assert.match(result, /^✗ Decoding_undoes_encoding\s+Not always true[^]*text\s+"(.)(?!\1).\1"/u);
        assert.match(result, /Why a handwritten test can miss it[^]*Try this/);
        assert.match(await run(page, 'public class T { [PropertyTest] public bool Holds(int n) => n == n; }'),
            /^✓ Holds\s+Held for all 100 examples[^]*not proof/);
    },
    async 'steps through the shrinking'() {
        const page = await open('/');

        // With a random seed, the first failure is sometimes the smallest example already, and then there are no steps.
        await run(page, 'public class T { [PropertyTest(Seed = 1)] public bool Small(List<int> numbers) => numbers.Sum(n => (long)n) < 1000; }');

        // The last step is the smallest example, not one of the values tried to explain the failure.
        await page.locator('.shrink input').press('End');
        assert.equal(await page.innerText('.step'), 'numbers = [1000]');
    },
    async 'tries the values in [Example] first'() {
        const page = await open('/');
        const code = 'public class T { [PropertyTest] [Example(42)] public bool Other(int n) => n != 42; }';
        assert.match(await run(page, code), /These values from \[Example\] break it:\s+n\s+42[^]*Explicit example failed:\n\s*n = 42/);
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
        const locked = (await page.inputValue('#code'))
            .replace('// Bug:', 'lock (this) { // Bug:').replace('return true;', 'return true; }');
        assert.match(await run(page, locked), /✓ Stock_is_thread_safe/);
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
