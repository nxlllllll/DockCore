import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { test } from 'node:test';
import { fileURLToPath } from 'node:url';
import { runInNewContext } from 'node:vm';
import { prepare, render } from './render.mjs';

const pins = { base: 'a'.repeat(40), head: 'b'.repeat(40) };
const csharp = 'sdk/DockCore.Sdk/Boundary.cs';

function sample(revision, status, pit = false) {
    const path = pit ? 'android/app/src/main/java/demo/Limit.kt' : csharp;
    const run = {
        engine: 'Mutato', module: 'DockCore.Sdk', version: '1', sdk: '11', options: ['--guard-removal'],
        scope: 'Full', status: 'Complete', count: 1, revision, sha256: 'c'.repeat(64)
    };
    if (pit) {
        Object.assign(run, {
            engine: 'PIT', module: ':app', runtime: 'JDK 21', variant: 'debug', options: ['DEFAULTS']
        });
    }
    const counts = { Killed: 0, Survived: 0, NoCoverage: 0, Invalid: 0, Skipped: 0, Inconclusive: 0, [status]: 1 };
    const start = { line: 4, column: 10 };
    const sources = { [path]: { text: 'outside excerpt\n\n// sample\nreturn x > 0;\n' } };
    const location = pit ? { path, mapping: 'ReportedLine', start, reportedLine: 4 }
        : { path, mapping: 'Span', start, end: { line: 4, column: 11 } };
    const mutations = [{
        location, operator: 'Boundary', description: 'changed boundary', status, rawStatus: status,
        replacement: pit ? null : '>=', killedBy: status === 'Killed' ? ['t'] : [],
        bytecode: pit ? { class: 'demo.Limit', method: 'check', descriptor: '(I)Z', indexes: [47], blocks: [1] } : null
    }];
    return { schemaVersion: 1, run, sources, tests: { t: 'tests.Zero' }, counts, mutations };
}

function fixture() {
    return {
        schemaVersion: 1, target: 'dev', source: 'topic', modules: [
            { base: sample(pins.base, 'Killed'), head: sample(pins.head, 'Survived') },
            { base: sample(pins.base, 'Survived', true), head: sample(pins.head, 'Killed', true) }
        ]
    };
}

// Exercise the trusted local viewer with a small DOM stand-in. Report strings stay data.
function open(input, options = pins) {
    const elements = new Map();
    function get(id) {
        if (!elements.has(id)) elements.set(id, {
            focus() {}, showModal() {}, addEventListener(event, listener) { this[event] = listener; }
        });
        return elements.get(id);
    }
    const document = { getElementById: get, ...get('document'), documentElement: { classList: { contains: () => false } } };
    get('data').textContent = JSON.stringify(prepare(input, options));
    runInNewContext(readFileSync(new URL('./report/view.js', import.meta.url), 'utf8'),
        { document, window: { scrollTo() {} } }, { timeout: 2000 });
    return { get, click: dataset => document.click({ target: { closest: () => ({ dataset }) } }) };
}

test('recompute transitions per module and preserve the source evidence of each engine', () => {
    const bundle = fixture();
    bundle.modules[0].rows = [{ kind: 'Improved' }];
    const [sdk, app] = prepare(bundle, pins).modules;
    assert.equal(sdk.rows[0].kind, 'Regression');
    assert.equal(sdk.rows[0].base[0].original, '>');
    assert.equal(sdk.rows[0].head[0].replacement, '>=');
    assert.deepEqual(sdk.rows[0].base[0].killedBy, ['tests.Zero']);
    assert.equal(app.rows[0].kind, 'Improved');
    assert.deepEqual(app.rows[0].head[0].bytecode.indexes, [47]);
    assert.equal(app.rows[0].head[0].original, null);
    assert.equal(app.rows[0].head[0].excerpt.find(l => l.focus).n, 4);
    assert.ok(!JSON.stringify(sdk).includes('outside excerpt'));
});

test('missing Kotlin line keeps the instruction without fabricating a source edit', () => {
    const input = fixture();
    for (const model of Object.values(input.modules[1])) {
        Object.assign(model.mutations[0].location, { start: null, reportedLine: 500, mapping: 'UnresolvedLine' });
    }
    const [row] = prepare(input, pins).modules[1].rows;
    assert.equal(row.match, 'Bytecode');
    assert.deepEqual(row.head[0].excerpt, []);
    assert.equal(row.head[0].reportedLine, 500);
});

test('refuse stale, duplicated, incomplete CI and mixed evidence', () => {
    const input = fixture();
    const wrong = { ...pins, base: pins.head };
    assert.throws(() => render(input, wrong), /stale/);
    assert.throws(() => render({ ...input, modules: [] }, pins), /v1 report/);
    assert.throws(() => render({ ...input, modules: input.modules.concat(input.modules) }, pins), /Duplicate/);
    delete input.modules[0].head;
    assert.throws(() => render(input, wrong), /Stale/);
    input.modules[0].base.run.job = '42';
    assert.throws(() => render(input, pins), /Incomplete CI/);
});

test('independent evidence never upgrades one-sided or incompatible results', () => {
    const input = fixture();
    const [sdk, app] = input.modules;
    sdk.head.run.version = '2';
    delete app.head;
    const note = { side: 'base', index: 0, title: 'Limit', summary: 'Check zero',
        probe: { result: 'Killed', evidence: 'check(0) fails only with the mutation.' } };
    app.notes = [note];
    const report = prepare(input, pins);
    assert.equal(report.modules[0].status, 'Unavailable');
    assert.deepEqual(report.modules[0].rows.map(r => r.kind), ['Pending', 'Pending']);
    const [row] = report.modules[1].rows;
    assert.equal(row.note.probe.result, 'Killed');
    assert.equal(row.kind, 'Pending');
    assert.deepEqual(row.head, []);
    assert.match(open(input).get('view').innerHTML, /Нет сопоставимых пар/);
    app.notes.push(note);
    assert.throws(() => prepare(input, pins), /duplicate/);
    app.notes = [{ ...note, change: 5 }];
    assert.throws(() => prepare(input, pins), /patch/);
    app.notes = [{ ...note, index: 4 }];
    assert.throws(() => prepare(input, pins), /observation/);
});

test('a probe follows its revision when the same mutation moves between lines', () => {
    const input = fixture();
    input.modules.shift();
    const [app] = input.modules;
    const location = app.head.mutations[0].location;
    app.head.sources[location.path].text = '// other\n// branch only\nreturn x > 0;\n';
    location.start.line = location.reportedLine = 3;
    for (const [side, branch, line] of [['base', 'dev', 4], ['head', 'topic', 3]]) {
        app.notes = [{ side, index: 0, title: 'Limit', summary: 'Check zero',
            probe: { result: 'Survived', evidence: 'Independent test passed.' } }];
        const [row] = prepare(input, pins).modules[0].rows;
        assert.equal(row.kind, 'Improved');
        assert.equal(row.note.side, side);
        assert.equal(row.note.index, 0);
        const { get, click } = open(input);
        const overview = get('view').innerHTML;
        click({ open: '0' });
        for (const html of [overview, get('drawer').innerHTML]) {
            assert.ok(html.includes('Отдельная проверка · ' + branch + ' · ' + pins[side].slice(0, 8)));
            assert.ok(html.includes('Limit.kt:' + line));
        }
        assert.equal(overview.includes('branch only'), side === 'head');
        assert.ok(!overview.includes('Limit.kt:' + (line === 3 ? 4 : 3)));
    }
});

function partialPit() {
    const input = fixture();
    input.modules.shift();
    const [pair] = input.modules;
    const shared = pair.head.mutations[0].location.path;
    const added = shared.replace('Limit.kt', 'Marker.kt');
    const removed = shared.replace('Limit.kt', 'Legacy.kt');
    const job = { engine: 'PIT', module: ':app', scope: 'Changed', job: '42', pipeline: '123' };
    const selection = { base: [shared, removed], head: [shared, added], unmapped: [] };
    pair.record = { ...pins, ...job, selection, status: 'Partial' };
    for (const side of ['base', 'head']) {
        Object.assign(pair[side].run, job, { files: selection[side], missing: [], baselineTests: 1,
            targets: ['demo.Limit', side === 'head' ? 'demo.Marker' : 'demo.Legacy'] });
    }
    return { input, pair, added, removed };
}

test('one-sided selection stays visible even when the file has no mutation rows', () => {
    const { input, added, removed } = partialPit();
    const { get, click } = open(input);
    assert.match(get('view').innerHTML, /Сопоставимых пар 1/);
    assert.match(get('view').innerHTML, /Различия выборок/);
    click({ tab: 'sources' });
    const html = get('view').innerHTML;
    assert.ok(html.includes(added) && html.includes(removed));
    assert.match(html, /Только в выборке dev/);
    assert.match(html, /Только в выборке topic/);
    assert.match(html, /Нет мутаций/);
    assert.doesNotMatch(html, /Новые файлы/);
    assert.equal(prepare(input, pins).modules[0].rows.length, 1);
});

test('Git additions separate zero mutants, missing classes, unselected files and real NoCoverage', () => {
    const { input, pair, added } = partialPit();
    const missing = added.replace('Marker', 'Missing');
    const outside = added.replace('Marker', 'Outside');
    const uncovered = added.replace('Marker', 'Uncovered');
    pair.record.selection.head.push(missing, uncovered);
    pair.head.run.missing.push(missing);
    pair.head.run.targets.push('demo.Uncovered');
    pair.head.sources[uncovered] = { text: 'return false' };
    const mutation = structuredClone(pair.head.mutations[0]);
    Object.assign(mutation, { status: 'NoCoverage', rawStatus: 'NO_COVERAGE', killedBy: [] });
    mutation.bytecode.class = 'demo.Uncovered';
    mutation.location = { path: uncovered, mapping: 'ReportedLine', start: { line: 1 }, reportedLine: 1 };
    pair.head.mutations.push(mutation);
    pair.head.run.count++;
    pair.head.counts.NoCoverage++;
    const options = { ...pins, addedFiles: [added, missing, outside, uncovered, 'docs/ignore.md'] };
    assert.deepEqual(prepare(input, options).modules[0].files.added, [
        { path: added, state: 'Empty' },
        { path: missing, state: 'MissingClass' },
        { path: outside, state: 'Unselected' },
        { path: uncovered, counts: { total: 1, NoCoverage: 1 } }
    ]);
    const { get, click } = open(input, options);
    assert.match(get('view').innerHTML, /Сопоставимых пар 1/);
    click({ tab: 'sources' });
    const html = get('view').innerHTML;
    assert.match(html, /Новые файлы · 4/);
    assert.match(html, /Marker\.kt<\/code>.*Нет мутаций/);
    assert.match(html, /Missing\.kt<\/code>.*Нет байткода/);
    assert.match(html, /Outside\.kt<\/code>.*Не проверен/);
    assert.match(html, /Uncovered\.kt<\/code>.*Без покрытия 1/);
    assert.doesNotMatch(html, /ignore\.md/);
});

test('a full SDK scan without selectors does not prove a new file was excluded', () => {
    const input = fixture();
    const path = 'sdk/DockCore.Sdk/Marker.cs';
    const options = { ...pins, addedFiles: [path] };
    input.modules[0].head.run.files = [];
    assert.deepEqual(prepare(input, options).modules[0].files.added, [{ path, state: 'Unknown' }]);
});

function singleMutatoDetails(replacement) {
    const input = fixture();
    input.modules = [{ base: input.modules[0].base }];
    input.modules[0].base.mutations[0].replacement = replacement;
    const { get, click } = open(input);
    click({ open: '0' });
    const html = get('drawer').innerHTML;
    assert.match(html, /tests\.Zero/);
    return html;
}

test('a missing Mutato replacement keeps the test details without a fabricated edit', () => {
    const html = singleMutatoDetails(null);
    assert.match(html, /Текст замены недоступен/);
    assert.doesNotMatch(html, /class="ln (minus|plus)"/);
});

test('an empty Mutato replacement is a deletion', () => {
    const html = singleMutatoDetails('');
    assert.match(html, /Удаление Mutato/);
    assert.match(html, /class="ln minus".*<code>&gt;<\/code>/);
    assert.match(html, /class="ln plus".*<code><\/code>/);
    assert.doesNotMatch(html, /Текст замены недоступен/);
});

test('the local viewer supports filters, search and both mutation details', () => {
    const { get, click } = open(fixture());
    assert.match(get('view').innerHTML, /100,0%/);
    click({ kind: 'risk' });
    assert.match(get('count').innerHTML, /Найдено 1 из 2/);
    assert.match(get('results').innerHTML, /Boundary.cs/);
    click({ open: '0' });
    assert.match(get('drawer').innerHTML, /tests.Zero/);
    assert.match(get('drawer').innerHTML, /Замена Mutato/);
    click({ tab: 'matrix' });
    get('view').input({ target: { id: 'query', value: 'demo.Limit' } });
    assert.doesNotMatch(get('results').innerHTML, /Boundary.cs/);
    assert.match(get('results').innerHTML, /Limit.kt/);
    click({ open: '1' });
    assert.match(get('drawer').innerHTML, /Инструкции/);
    assert.doesNotMatch(get('drawer').innerHTML, /Замена Mutato/);
    click({ tab: 'sources' });
    assert.match(get('view').innerHTML, /SHA-256/);
});

test('all markup from reports stays text and only the bundled CSS and JS are allowed', () => {
    const input = fixture();
    const marker = '</script><img src="x"><script>marker</script>\u2028$&';
    input.target = marker;
    input.changes = [{ path: marker, patch: '@@ -1 +1 @@\n-a\n+' + marker }];
    input.modules[0].notes = [{ side: 'head', index: 0, title: marker, summary: marker, change: 0 }];
    input.modules[0].head.mutations[0].replacement = marker;
    input.modules[0].base.tests.t = marker;
    const html = render(input, pins);
    assert.doesNotMatch(html, /<img|<script src=|unsafe-inline|APP_HASH|CSS_HASH/);
    const embedded = html.match(/<script type="application\/json" id="data">([\s\S]+?)<\/script>/)[1];
    assert.equal(JSON.parse(embedded).target, marker);
    for (const tag of ['script', 'style']) {
        const payload = html.split('<' + tag + '>')[1].split('</' + tag + '>')[0];
        const hash = createHash('sha256').update(payload).digest('base64');
        assert.ok(html.includes(tag + "-src 'sha256-" + hash + "'"));
    }
    const { get, click } = open(input);
    for (const element of ['subtitle', 'view', 'drawer']) {
        if (element === 'drawer') click({ open: '0' });
        assert.match(get(element).innerHTML, /&lt;img/);
        assert.doesNotMatch(get(element).innerHTML, /<img|<script/);
    }
});

test('empty scans show no measured rate or invented coverage', () => {
    const input = fixture();
    for (const pair of input.modules) {
        for (const model of Object.values(pair)) {
            model.run.status = 'Empty';
            model.run.count = 0;
            model.mutations = [];
            model.counts.Killed = model.counts.Survived = 0;
        }
    }
    const html = open(input).get('view').innerHTML;
    assert.doesNotMatch(html, /NaN|Infinity|0,0%/);
    assert.match(html, /Нет данных для сравнения/);
});

test('a change excerpt highlights the inserted literal and escapes its markup', () => {
    const input = fixture();
    input.changes = [{ path: 'Sample.kt', patch: '@@ -4 +4 @@\n-listOf("a")\n+listOf("<h>", "a")' }];
    const { get, click } = open(input);
    click({ tab: 'code' });
    assert.match(get('view').innerHTML, /<mark>&quot;&lt;h&gt;&quot;, <\/mark>/);
});

test('SDK CI evidence is bound to the exact job before rendering', () => {
    const input = fixture();
    const sdk = input.modules[0];
    for (const model of [sdk.base, sdk.head]) {
        Object.assign(model.run, { job: '42', pipeline: '123', files: [] });
    }
    sdk.record = {
        ...pins, job: '42', pipeline: '123', scope: 'Full', module: 'DockCore.Sdk', engine: 'Mutato',
        status: 'Complete', selection: { base: [], head: [], unmapped: [] }
    };
    assert.equal(prepare(input, pins).modules[0].status, 'Complete');
    assert.throws(() => render(input, { explore: true }), /pinned/);
    sdk.record.job = '43';
    assert.throws(() => render(input, pins), /job/);
});

test('CLI makes archive use explicit and refuses to replace an existing file', t => {
    const dir = mkdtempSync(join(tmpdir(), 'mutation-html-'));
    t.after(() => rmSync(dir, { recursive: true, force: true }));
    const script = fileURLToPath(new URL('render.mjs', import.meta.url));
    const input = join(dir, 'archive.json');
    const output = join(dir, 'local report.html');
    const data = fixture();
    delete data.modules[0].head.run.revision;
    writeFileSync(input, JSON.stringify(data));
    const run = (...args) => spawnSync(process.execPath, [script, input, output, ...args], { encoding: 'utf8' });
    assert.match(run(pins.base, pins.head, '--git', 'git').stderr, /absolute Git path/);
    assert.match(run(pins.base, pins.head, '--git', script).stderr, /outside the checkout/);
    assert.equal(run(pins.base, pins.head).status, 1);
    const result = run('--explore');
    assert.equal(result.status, 0, result.stderr);
    const html = readFileSync(output, 'utf8');
    assert.match(html, /"explore":true/);
    assert.equal(run('--explore').status, 1);
    assert.equal(readFileSync(output, 'utf8'), html);
});
