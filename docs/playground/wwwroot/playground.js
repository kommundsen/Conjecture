import { startEngine } from './engine.js';
import { examples, threadExamples } from './examples.js';
import { highlight } from './highlight.js';

const threads = document.documentElement.hasAttribute('data-threads');
const savedCode = threads ? 'conjecture-playground-threads' : 'conjecture-playground';
const savedExample = `${savedCode}-example`;
const [code, colors, picker, run, stop, status, about, results] =
    ['code', 'colors', 'example', 'run', 'stop', 'status', 'about', 'results'].map(id => document.getElementById(id));

let engine;
let runNumber = 0;

function showProgress(loaded, total) {
    status.textContent = `Loading .NET: ${loaded} of ${total} files`;
}

// Without threads, .NET runs in a worker. "Stop" ends the worker and starts a new one.
function startWorker() {
    const worker = new Worker(new URL('./worker.js', import.meta.url), { type: 'module' });
    const calls = new Map();
    let nextId = 0;
    const ready = new Promise((resolve, reject) => {
        worker.onerror = event => reject(new Error(event.message || 'The worker could not start.'));
        worker.onmessage = ({ data }) => {
            if (data.progress) {
                showProgress(...data.progress);
            } else if (data.ready) {
                resolve();
            } else if (data.failed) {
                reject(new Error(data.failed));
            } else {
                const { resolve: done, reject: fail } = calls.get(data.id);
                calls.delete(data.id);
                data.error ? fail(new Error(data.error)) : done(data.result);
            }
        };
    });
    const call = (method, argument) => new Promise((resolve, reject) => {
        calls.set(++nextId, { resolve, reject });
        worker.postMessage({ id: nextId, method, argument });
    });
    return {
        ready,
        compile: source => call('compile', source),
        runProperty: index => call('runProperty', index),
        stop: () => {
            worker.terminate();
            start();
        },
    };
}

// With threads, .NET has to start on the page's own thread, and moves its work to workers itself.
function startThreads() {
    const started = startEngine(new URL('./threads/_framework/', import.meta.url), showProgress);
    return {
        ready: started,
        compile: async source => (await started).compile(source),
        runProperty: async index => (await started).runProperty(index),
        stop: () => location.reload(),
    };
}

async function start() {
    run.disabled = true;
    stop.disabled = true;
    const begin = performance.now();
    const current = engine = threads ? startThreads() : startWorker();
    try {
        await current.ready;

        // The first compilation is the slowest, so do one before the reader asks.
        status.textContent = 'Warming up the C# compiler';
        await current.compile('public static class Warmup { [PropertyTest] public static bool Holds(int n) => n == n; }');
        await current.runProperty(0);
        status.textContent = `Ready in ${seconds(performance.now() - begin)}`;
        run.disabled = false;
    } catch (error) {
        status.textContent = `Couldn't start: ${error.message}`;
    }
}

function seconds(milliseconds) {
    return milliseconds < 1000 ? `${Math.round(milliseconds)} ms` : `${(milliseconds / 1000).toFixed(1)} s`;
}

function element(tag, className, text) {
    const node = document.createElement(tag);
    node.className = className;
    node.textContent = text ?? '';
    return node;
}

function showErrors(errors) {
    for (const { line, column, id, message } of errors) {
        const button = element('button', 'error', `Line ${line}: ${message} (${id})`);
        button.onclick = () => {
            const position = code.value.split('\n').slice(0, line - 1).join('\n').length + (line > 1 ? 1 : 0) + column - 1;
            code.focus();
            code.setSelectionRange(position, position);
        };
        results.append(button);
    }
}

function showProperty(result) {
    const { name, passed, exampleCount, smallest, message, output, milliseconds } = result;
    const card = element('section', passed ? 'property passed' : 'property failed');
    card.append(element('h2', '', `${passed ? '✓' : '✗'} ${name}`));
    if (passed) {
        showPassed(card, exampleCount);
    } else if (smallest) {
        showSmallest(card, result);
    } else {
        card.append(element('p', 'verdict', 'Failed:'), element('pre', 'message', message.trim()));
    }
    if (output) {
        card.append(details('Console output', element('pre', '', output)));
    }
    if (smallest) {
        card.append(details('Test output', element('pre', 'message', message.trim())));
    }
    card.append(element('p', 'time', seconds(milliseconds)));
    results.append(card);
}

function showPassed(card, exampleCount) {
    if (exampleCount === 1) {
        card.append(element('p', 'verdict', 'Passed.'));
        return;
    }
    card.append(
        element('p', 'verdict', `Held for all ${exampleCount} examples that Conjecture tried.`),
        element('p', '', 'That is good evidence, but not proof: a value that was not tried can still fail.'),
        details('What does this tell me?', element('p', '',
            'The test only checks what the property says. A sort that returns an empty list '
            + 'passes a property that only checks the order.')));
}

function showSmallest(card, { smallest, failingExamples }) {
    const values = element('dl', 'values');
    for (const { name, value, remark } of smallest.values) {
        const cell = element('dd', value.includes('\n') ? 'lines' : '', value);
        if (remark) {
            cell.append(element('span', 'remark', remark));
        }
        values.append(element('dt', '', name), cell);
    }
    card.append(element('p', 'verdict', smallest.foundAfter === null
        ? 'Not always true. These values from [Example] break it:'
        : 'Not always true. The simplest example that Conjecture found:'), values);
    if (smallest.remark) {
        card.append(element('p', '', smallest.remark));
    }
    if (smallest.reason) {
        card.append(element('p', '', smallest.reason));
    }
    if (failingExamples.length > 1) {
        const found = `Random example ${smallest.foundAfter} was the first to fail. Conjecture then made it simpler, `
            + 'as long as it kept failing. Drag to see how.';
        card.append(element('h3', '', 'How it was found'), element('p', '', found), shrinkSteps(failingExamples));
    }
    card.append(details('What does this tell me?', element('p', '',
        'The code and the property disagree. Often the code has a bug, but the property can also ask for too much. '
        + 'The example is real: calling the code with these values fails every time, unless the code depends on '
        + 'something else, such as the time or other threads.')));
}

function details(title, content) {
    const node = element('details', '');
    node.append(element('summary', '', title), content);
    return node;
}

function showNext() {
    const { missed, next, code: original } = available[picker.selectedIndex];
    if (code.value === original) {
        const box = element('section', 'next');
        if (missed) {
            box.append(element('h2', '', 'Why a handwritten test can miss it'), element('p', '', missed));
        }
        box.append(element('h2', '', 'Try this'), element('p', '', next));
        results.append(box);
    }
}

function shrinkSteps(steps) {
    const box = element('div', 'shrink');
    const label = element('label', '');
    const text = element('span', '');
    const slider = element('input', '');
    const example = element('pre', 'step');
    Object.assign(slider, { type: 'range', min: 0, max: steps.length - 1, value: 0 });
    const show = () => {
        const step = Number(slider.value);
        text.textContent = step === 0 ? 'First failure' : step === steps.length - 1 ? 'Simplest failure' : `Simpler, step ${step} of ${steps.length - 1}`;
        example.textContent = steps[step];
    };
    slider.oninput = show;
    label.append(text, slider);
    box.append(label, example);
    show();

    if (!matchMedia('(prefers-reduced-motion: reduce)').matches) {
        const pause = Math.max(40, Math.min(300, 2500 / steps.length));
        const timer = setInterval(() => {
            slider.value = Number(slider.value) + 1;
            show();
            if (Number(slider.value) >= steps.length - 1) {
                clearInterval(timer);
            }
        }, pause);
        slider.onpointerdown = slider.onkeydown = () => clearInterval(timer);
    } else {
        slider.value = steps.length - 1;
        show();
    }
    return box;
}

run.onclick = async () => {
    const current = engine;
    const number = ++runNumber;
    const stopped = () => current !== engine || number !== runNumber;
    results.replaceChildren();
    run.disabled = true;
    stop.disabled = false;
    try {
        status.textContent = 'Compiling';
        const begin = performance.now();
        const { errors, properties } = await current.compile(code.value);
        const compiled = performance.now();
        showErrors(errors);
        for (const [index, name] of properties.entries()) {
            status.textContent = `Running ${name}`;
            const result = await current.runProperty(index);
            if (stopped()) {
                return;
            }
            showProperty(result);
        }
        showNext();
        status.textContent = errors.length > 0 ? 'The code has errors'
            : properties.length === 0 ? 'No methods with [PropertyTest] or [Fact] found'
            : `Compiled in ${seconds(compiled - begin)}, ran in ${seconds(performance.now() - compiled)}`;
    } catch (error) {
        status.textContent = `The run failed: ${error.message}`;
    }
    run.disabled = false;
    stop.disabled = true;
};

stop.onclick = () => {
    results.replaceChildren();
    engine.stop();
};

code.onkeydown = event => {
    if (event.key === 'Enter' && (event.ctrlKey || event.metaKey)) {
        event.preventDefault();
        run.click();
    } else if (event.key === 'Enter') {
        event.preventDefault();
        const line = code.value.slice(0, code.selectionStart).split('\n').at(-1);
        const indent = line.match(/^ */)[0] + (line.trimEnd().endsWith('{') ? '    ' : '');
        document.execCommand('insertText', false, `\n${indent}`);
    }
};
code.oninput = () => {
    sessionStorage.setItem(savedCode, code.value);
    showColors();
};
code.onscroll = alignColors;

// The colored text lies behind the text box, whose own text is transparent.
function showColors() {
    // A <pre> doesn't show an empty last line.
    colors.replaceChildren(...highlight(code.value), '\n');
    alignColors();
}

function alignColors() {
    colors.style.transform = `translate(${-code.scrollLeft}px, ${-code.scrollTop}px)`;
}

const available = threads ? threadExamples : examples;
picker.append(...available.map(({ title }) => new Option(title)));
picker.selectedIndex = Math.max(0, available.findIndex(({ title }) => title === sessionStorage.getItem(savedExample)));
picker.onchange = () => {
    about.textContent = available[picker.selectedIndex].about;
    code.value = available[picker.selectedIndex].code;
    showColors();
    sessionStorage.removeItem(savedCode);
    sessionStorage.setItem(savedExample, picker.value);
    results.replaceChildren();
};
about.textContent = available[picker.selectedIndex].about;
code.value = sessionStorage.getItem(savedCode) ?? available[picker.selectedIndex].code;
showColors();
start();
