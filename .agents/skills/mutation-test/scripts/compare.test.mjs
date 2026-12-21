import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { mkdtempSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { test } from 'node:test';
import { fileURLToPath } from 'node:url';
import { compare } from './compare.mjs';

const base = '1'.repeat(40);
const head = '2'.repeat(40);
const pins = { base, head };
const file = 'sdk/DockCore.Sdk/Limit.cs';
const kotlin = 'android/app/src/main/java/demo/Limit.kt';
const line = 'return x > 0;';

function model(revision, statuses, pit = false) {
    const run = {
        revision, scope: 'Full', status: statuses.length ? 'Complete' : 'Empty',
        version: '1', count: statuses.length, sha256: 'a'.repeat(64), options: ['--guard-removal'],
        module: 'DockCore.Sdk', engine: 'Mutato', sdk: '11.0'
    };
    if (pit) {
        Object.assign(run, {
            engine: 'PIT', module: ':app', runtime: 'JDK 21', variant: 'debug', options: ['DEFAULTS']
        });
    }
    const path = pit ? kotlin : file;
    const counts = { Killed: 0, Survived: 0, NoCoverage: 0, Invalid: 0, Skipped: 0, Inconclusive: 0 };
    const mutations = statuses.map((status, i) => {
        counts[status]++;
        const location = pit
            ? { path, mapping: 'ReportedLine', reportedLine: 1, start: { line: 1, column: null }, end: null }
            : { path, mapping: 'Span', start: { line: 1, column: 10 }, end: { line: 1, column: 11 } };
        return {
            status, rawStatus: status, location, engineId: String(i), operator: 'Boundary',
            description: 'changed boundary', replacement: pit ? null : ['>=', '<', '=='][i],
            bytecode: pit ? {
                class: 'demo.Limit', method: 'check', descriptor: '(I)Z', indexes: [10 + i], blocks: [0]
            } : null
        };
    });
    return { schemaVersion: 1, run, sources: { [path]: { text: line } }, counts, mutations };
}

function ci(left, right) {
    const record = {
        base, head, module: 'DockCore.Sdk', engine: 'Mutato', scope: 'Changed',
        job: '42', pipeline: '123', status: 'Complete', selection: { base: [file], head: [file], unmapped: [] }
    };
    for (const { run } of [left, right]) {
        Object.assign(run, { job: '42', pipeline: '123', scope: 'Changed', files: [file] });
        run.options.push('--files', 'Limit.cs');
    }
    return { ...pins, record };
}

test('all verdict transitions, including losing and gaining coverage', () => {
    const statuses = ['Killed', 'Survived', 'NoCoverage'];
    const expected = [
        ['Stable', 'Regression', 'LostCoverage'],
        ['Improved', 'Inherited', 'LostCoverage'],
        ['Covered', 'Weak', 'Uncovered']
    ];
    for (const [i, from] of statuses.entries()) {
        for (const [j, to] of statuses.entries()) {
            const result = compare(model(base, [from]), model(head, [to]), pins);
            assert.equal(result.status, 'Complete');
            assert.deepEqual(result.counts, { [expected[i][j]]: 1 });
        }
    }
    for (const status of ['Skipped', 'Invalid', 'Inconclusive']) {
        assert.deepEqual(compare(model(base, [status]), model(head, ['Survived']), pins).counts, { Inconclusive: 1 });
    }
});

test('Mutato pairs by edit across shifted lines, changed IDs and reordered rows', () => {
    const left = model(base, ['Killed', 'Survived']);
    const right = model(head, ['Survived', 'Killed']);
    right.sources[file].text = '// shifted\n' + line;
    right.mutations.reverse();
    for (const row of right.mutations) {
        row.engineId = 'new-' + row.engineId;
        row.location.start.line++;
        row.location.end.line++;
        row.killedBy = [];
    }
    assert.deepEqual(compare(left, right, pins).rows, [
        { base: [0], head: [1], match: 'Source', kind: 'Regression' },
        { base: [1], head: [0], match: 'Source', kind: 'Improved' }
    ]);
    right.sources[file].text += '\n' + line;
    assert.deepEqual(compare(left, right, pins).counts, { Ambiguous: 2 });
});

test('same position with a different operation, code or replacement has no matched verdict', () => {
    const left = model(base, ['Killed']);
    for (const change of [
        m => { m.mutations[0].operator = 'Negation'; },
        m => { m.mutations[0].replacement = ''; },
        m => { m.sources[file].text = 'return x > 1;'; }
    ]) {
        const right = model(head, ['Survived']);
        change(right);
        assert.deepEqual(compare(left, right, pins).counts, { Missing: 1, NewSurvivor: 1 });
    }
});

test('duplicates remain one ambiguous group retaining all input references', () => {
    const left = model(base, ['Killed', 'Killed']);
    left.mutations[1].replacement = '>=';
    const result = compare(left, model(head, ['Survived']), pins);
    assert.deepEqual(result.rows, [{ base: [0, 1], head: [0], match: 'Exact', kind: 'Ambiguous' }]);
});

test('PIT distinguishes instructions sharing a line and overloads', () => {
    const left = model(base, ['Killed', 'Survived'], true);
    const right = model(head, ['Survived', 'Killed'], true);
    right.mutations.reverse();
    assert.deepEqual(compare(left, right, pins).counts, { Regression: 1, Improved: 1 });
    right.mutations[0].bytecode.descriptor = '(J)Z';
    assert.deepEqual(compare(left, right, pins).counts, { Regression: 1, Missing: 1, New: 1 });
});

test('generated PIT lines require unchanged source, missing paths stay unresolved', () => {
    const left = model(base, ['Survived'], true);
    const right = model(head, ['Killed'], true);
    for (const m of [left, right]) {
        Object.assign(m.mutations[0].location, { mapping: 'UnresolvedLine', reportedLine: 12, start: null });
    }
    const result = compare(left, right, pins);
    assert.equal(result.rows[0].match, 'Bytecode');
    assert.equal(result.rows[0].kind, 'Improved');
    right.sources[kotlin].text += '\n// changed';
    assert.deepEqual(compare(left, right, pins).counts, { Unresolved: 2 });
});

test('one unresolved file cannot create a new survivor in the matching class', () => {
    const left = model(base, ['Killed'], true);
    const right = model(head, ['Survived'], true);
    Object.assign(left.mutations[0].location, { mapping: 'UnresolvedFile', path: null, start: null });
    left.sources = {};
    assert.deepEqual(compare(left, right, pins).counts, { Unresolved: 2 });
});

test('unusable inputs cannot produce a clean comparison', () => {
    const left = model(base, ['Killed']);
    for (const status of ['Failed', 'Partial', 'Empty', 'Incompatible', 'NoSelection']) {
        const right = model(head, []);
        right.run.status = status;
        if (status !== 'Empty') right.counts = null;
        const result = compare(left, right, pins);
        assert.equal(result.status, 'Unavailable');
        assert.equal(result.counts, null);
        assert.deepEqual(result.rows, []);
    }
    for (const change of [{ sdk: undefined }, { version: '2' }, { options: [] }, { scope: 'Targeted' }]) {
        const right = model(head, ['Survived']);
        Object.assign(right.run, change);
        assert.equal(compare(left, right, pins).status, 'Unavailable');
    }
    const a = model(base, ['Killed'], true);
    for (const change of [{ variant: 'release' }, { runtime: 'JDK 17' }, { options: ['STRONGER'] }]) {
        const b = model(head, ['Survived'], true);
        Object.assign(b.run, change);
        assert.equal(compare(a, b, pins).status, 'Unavailable');
    }
});

test('rejects stale pins, unsupported or damaged models and different modules', () => {
    const left = model(base, ['Killed']);
    const right = model(head, ['Survived']);
    assert.throws(() => compare(right, left, pins), /stale/);
    assert.throws(() => compare(left, model(head, ['Killed'], true), pins), /modules/);
    for (const damage of [
        m => { m.schemaVersion++; },
        m => { m.counts.Killed++; },
        m => { m.mutations[0].location.start.column = 0; },
        m => { delete m.sources[file]; }
    ]) {
        const broken = structuredClone(right);
        damage(broken);
        assert.throws(() => compare(left, broken, pins));
    }
});

test('SDK job binds both revisions, pipeline, job, scope and selectors', () => {
    const left = model(base, ['Killed']);
    const right = model(head, ['Survived']);
    const opts = ci(left, right);
    assert.deepEqual(compare(left, right, opts).counts, { Regression: 1 });
    assert.throws(() => compare(left, right, pins), /record/);
    assert.throws(() => compare(left, right, { explore: true }), /record/);
    for (const change of [{ head: base }, { job: '41' }, { pipeline: '124' }, { scope: 'Full' }]) {
        assert.throws(() => compare(left, right, { ...pins, record: { ...opts.record, ...change } }), /record/);
    }
    opts.record.status = 'Failed';
    assert.equal(compare(left, right, opts).status, 'Unavailable');
    opts.record.status = 'Complete';
    right.run.options.pop();
    assert.throws(() => compare(left, right, opts), /selectors/);
    right.run.files = [];
    assert.throws(() => compare(left, right, opts), /selection/);
});

test('partial SDK comparisons expose gaps and exclude one-sided files from new survivors', () => {
    const left = model(base, ['Killed']);
    const right = model(head, ['Survived', 'Survived']);
    const opts = ci(left, right);
    const added = 'sdk/DockCore.Sdk/Other.cs';
    right.run.files.push(added);
    right.run.options.push('--files', 'Other.cs');
    right.mutations[1].location.path = added;
    right.sources[added] = { text: line };
    opts.record.selection.head.push(added);
    opts.record.selection.unmapped.push('OtherTests.cs');
    assert.throws(() => compare(left, right, opts), /complete/);
    opts.record.status = 'Partial';
    const result = compare(left, right, opts);
    assert.equal(result.status, 'Partial');
    assert.deepEqual(result.unmapped, ['OtherTests.cs']);
    assert.deepEqual(result.counts, { Regression: 1, OutsideScope: 1 });
});

function pitPair(scope) {
    const left = model(base, ['Killed'], true);
    const right = model(head, ['Survived'], true);
    const meta = { scope, job: '42', pipeline: '123', engine: 'PIT', module: ':app' };
    for (const { run } of [left, right]) {
        Object.assign(run, meta, { files: [kotlin], targets: ['demo.Limit'], missing: [], baselineTests: 2 });
    }
    const selection = { base: [kotlin], head: [kotlin], unmapped: [] };
    const record = { ...pins, ...meta, selection, status: 'Complete' };
    return { left, right, options: { ...pins, record } };
}

test('PIT jobs bind both scopes to the exact module, job, sources, baseline and classes', () => {
    for (const scope of ['Changed', 'Full']) {
        const { left, right, options } = pitPair(scope);
        assert.deepEqual(compare(left, right, options).counts, { Regression: 1 });
        assert.throws(() => compare(left, right, pins), /pinned/);
        for (const change of [
            { module: ':core-common' }, { job: '9' }, { baselineTests: 0 },
            { targets: ['demo.Other'] }, { missing: [kotlin] }, { files: [] }
        ]) {
            const wrong = { ...right, run: { ...right.run, ...change } };
            assert.throws(() => compare(left, wrong, options), /modules|record|baseline|selection|resolution/);
        }
        right.run.runtime = 'JDK 25';
        assert.equal(compare(left, right, options).status, 'Unavailable');
    }
});

test('PIT class resolution gaps and one-sided files stay out of new survivors even for Full', () => {
    for (const absent of [true, false]) {
        const { left, right, options } = pitPair('Full');
        const other = kotlin.replace('Limit.kt', 'Other.kt');
        right.run.targets.push('demo.Other');
        right.run.files.push(other);
        options.record.selection.head.push(other);
        right.sources[other] = { text: line };
        const row = structuredClone(right.mutations[0]);
        row.bytecode.class = 'demo.Other';
        row.location.path = other;
        right.mutations.push(row);
        right.run.count++;
        right.counts.Survived++;
        if (!absent) {
            left.run.files.push(other);
            left.run.missing.push(other);
            options.record.selection.base.push(other);
        }
        assert.throws(() => compare(left, right, options), /complete|resolution/);
        options.record.status = 'Partial';
        const result = compare(left, right, options);
        assert.deepEqual(result.unmapped, absent ? [] : ['base: ' + other]);
        assert.deepEqual(result.counts, { Regression: 1, OutsideScope: 1 });
    }
});

test('CLI requires explicit exploration of historic runs and emits no result on errors', t => {
    const dir = mkdtempSync(join(tmpdir(), 'mutation-pair-'));
    t.after(() => rmSync(dir, { recursive: true, force: true }));
    const script = fileURLToPath(new URL('compare.mjs', import.meta.url));
    const paths = ['base', 'head'].map(side => {
        const path = join(dir, side + ' run.json');
        writeFileSync(path, JSON.stringify(model(undefined, ['Killed'])));
        return path;
    });
    const run = (...args) => spawnSync(process.execPath, [script, ...paths, ...args], { encoding: 'utf8' });
    const stale = run(base, head);
    assert.equal(stale.status, 1);
    assert.equal(stale.stdout, '');
    const result = run('--explore');
    assert.equal(result.status, 0, result.stderr);
    assert.equal(JSON.parse(result.stdout).status, 'Exploratory');
});
