import { createHash } from 'node:crypto';
import { execFileSync } from 'node:child_process';
import { readFileSync, realpathSync, writeFileSync } from 'node:fs';
import { isAbsolute, relative, sep } from 'node:path';
import { compare, validateModel } from './compare.mjs';

const text = value => typeof value === 'string' && value.trim().length > 0;
const sha = value => text(value) && /^[a-f0-9]{40}$/.test(value);

function check(ok, message) {
    if (!ok) throw new Error(message);
}

// Keep only the excerpt needed by the viewer. Never read a path supplied by a report.
function evidence(model, index) {
    const row = model.mutations[index];
    const { path, reportedFile, reportedLine, start, end, mapping } = row.location;
    const excerpt = [];
    let original = null;
    if (start && ['Span', 'ReportedLine'].includes(mapping)) {
        const lines = model.sources[path].text.split('\n');
        const last = end?.line ?? start.line;
        check(Number.isInteger(start.line) && start.line > 0 && Number.isInteger(last)
            && last >= start.line && last <= lines.length, 'Invalid excerpt location.');
        const first = Math.max(1, start.line - 2);
        for (let n = first; n <= Math.min(lines.length, last + 2); n++) {
            excerpt.push({ n, code: lines[n - 1], focus: n >= start.line && n <= last });
        }
        if (mapping === 'Span') {
            const span = lines.slice(start.line - 1, last);
            span[span.length - 1] = span.at(-1).slice(0, end.column - 1);
            span[0] = span[0].slice(start.column - 1);
            original = span.join('\n');
        }
    }
    function tests(ids) {
        if (ids == null) return null;
        return ids.map(id => Object.hasOwn(model.tests, id) ? model.tests[id] : String(id));
    }
    return {
        index, path: path ?? reportedFile, line: start?.line ?? null, reportedLine, mapping, excerpt,
        original, replacement: row.replacement, status: row.status, rawStatus: row.rawStatus,
        operator: row.operator, description: row.description, bytecode: row.bytecode, reason: row.reason,
        killedBy: tests(row.killedBy), coveredBy: tests(row.coveredBy), testsRun: row.testsRun
    };
}

function attachNotes(rows, notes, changes) {
    for (const note of notes) {
        const { side, index, title, summary, change, probe } = note;
        check(['base', 'head'].includes(side) && Number.isInteger(index) && text(title) && text(summary),
            'Expected an indexed observation with a title and summary.');
        const row = rows.find(row => row[side].some(item => item.index === index));
        check(row && !row.note && row.kind !== 'Ambiguous' && row[side].length === 1,
            'Missing, duplicate or ambiguous observation.');
        check(change == null || (Number.isInteger(change) && changes[change]), 'Unknown patch.');
        check(!probe || (['Killed', 'Survived', 'Inconclusive'].includes(probe.result) && text(probe.evidence)),
            'Missing independent probe evidence.');
        row.note = { side, index, title, summary, change, probe };
    }
}

// Read Git only on explicit CLI input. A path in an artifact cannot select an executable.
function gitAdditions(path, base, head) {
    check(isAbsolute(path) && sha(base) && sha(head), 'Expected an absolute Git path and two verified SHAs.');
    const git = realpathSync.native(path);
    const local = relative(realpathSync.native('.'), git);
    check(isAbsolute(local) || local.startsWith('..' + sep), 'Use Git outside the checkout.');
    const diff = execFileSync(git, ['diff', '--no-relative', '--no-ext-diff', '--no-textconv',
        '--find-renames', '--diff-filter=A', '--name-only', '-z', base, head, '--'], { encoding: 'utf8' });
    return diff.split('\0').filter(Boolean);
}

// A selected file may have no mutations. Count engine rows separately from comparable pairs.
function fileSummary(model, paths) {
    if (!paths.length) return [];
    const selected = new Set(model?.run.files ?? []);
    const missing = new Set(model?.run.missing ?? []);
    const totals = new Map();
    let unresolved = false;
    for (const { location, status } of model?.mutations ?? []) {
        if (!location.path) {
            unresolved = true;
            continue;
        }
        const counts = totals.get(location.path) ?? { total: 0 };
        counts[status] = (counts[status] ?? 0) + 1;
        counts.total++;
        totals.set(location.path, counts);
    }
    return paths.sort().map(path => {
        if (missing.has(path)) return { path, state: 'MissingClass' };
        const counts = totals.get(path);
        if (counts) return { path, counts };
        if (model.run.status === 'NoSelection') return { path, state: 'Unselected' };
        if (!model.counts) return { path, state: 'Unknown' };
        if (!selected.has(path)) {
            const scoped = Array.isArray(model.run.files) && (model.run.scope === 'Changed' || model.run.engine === 'PIT');
            return { path, state: scoped ? 'Unselected' : 'Unknown' };
        }
        return { path, state: unresolved ? 'Unresolved' : 'Empty' };
    });
}

function fileScope({ base, head, record }, name, additions) {
    const source = name === 'DockCore.Sdk' ? /^sdk\/DockCore\.Sdk\/.*\.cs$/ :
        new RegExp('^android/' + name.slice(1) + '/src/main/.*\\.(kt|java)$');
    const added = new Set(head ? additions.filter(path => source.test(path)) : []);
    const paired = base && head && Array.isArray(base.run.files) && Array.isArray(head.run.files)
        && record?.status !== 'Failed';
    const left = new Set(paired ? base.run.files : []);
    const right = new Set(paired ? head.run.files : []);
    return {
        added: fileSummary(head, [...added]),
        base: fileSummary(base, [...left].filter(path => !right.has(path))),
        head: fileSummary(head, [...right].filter(path => !left.has(path) && !added.has(path)))
    };
}

function collect(pair, options, changes) {
    const { base, head, record, notes = [] } = pair;
    const name = (base ?? head)?.run?.module;
    check(name && Array.isArray(notes), 'Expected a module with at least one run.');
    let comparison;
    if (base && head) {
        comparison = compare(base, head, { ...options, record });
    } else {
        const model = base ?? head;
        validateModel(model);
        check(!record && model.run.pipeline == null && model.run.job == null, 'Incomplete CI pair.');
        check(options.explore || model.run.revision === (base ? options.base : options.head), 'Stale single run.');
    }

    // Preserve individual engine results even when a transition cannot be established.
    const groups = comparison?.rows.length ? comparison.rows : [
        ...(base?.mutations ?? []).map((_, i) => ({ kind: 'Pending', base: [i], head: [] })),
        ...(head?.mutations ?? []).map((_, i) => ({ kind: 'Pending', base: [], head: [i] }))
    ];
    const rows = groups.map(group => ({
        kind: group.kind, match: group.match,
        base: group.base.map(i => evidence(base, i)),
        head: group.head.map(i => evidence(head, i))
    }));
    attachNotes(rows, notes, changes);
    function metadata(model) {
        if (!model) return null;
        const { engine, version, revision, scope, pipeline, job, sdk, runtime, variant, status,
            options, elapsedSeconds, sha256 } = model.run;
        return {
            run: {
                engine, version, revision, scope, pipeline, job, sdk, runtime, variant, status,
                options, elapsedSeconds, sha256, count: model.counts ? model.mutations.length : null
            },
            counts: model.counts
        };
    }
    return {
        name, base: metadata(base), head: metadata(head), rows,
        files: fileScope(pair, name, options.addedFiles ?? []),
        status: comparison?.status ?? 'Single', issues: comparison?.issues ?? [],
        unmapped: comparison?.unmapped ?? []
    };
}

export function prepare(input, options) {
    const { schemaVersion, target, source, modules, changes = [] } = input;
    check(schemaVersion === 1 && text(target) && text(source) && Array.isArray(modules) && modules.length,
        'Expected a v1 report with branch labels and module inputs.');
    check(options.explore || (sha(options.base) && sha(options.head)), 'Supply both verified SHAs or --explore.');
    check(Array.isArray(changes) && changes.every(c => text(c.path) && text(c.patch)), 'Invalid change excerpt.');
    const results = modules.map(pair => collect(pair, options, changes));
    check(new Set(results.map(m => m.name)).size === results.length, 'Duplicate module.');
    return {
        target, source, changes, modules: results, explore: Boolean(options.explore),
        base: options.explore ? null : options.base, head: options.explore ? null : options.head
    };
}

const asset = name => readFileSync(new URL('./report/' + name, import.meta.url), 'utf8').replace(/\r\n?/g, '\n');
const digest = value => createHash('sha256').update(value).digest('base64');

export function render(input, options) {
    const data = JSON.stringify(prepare(input, options)).replace(/[<>&\u2028\u2029]/g,
        ch => '\\u' + ch.charCodeAt(0).toString(16).padStart(4, '0'));
    const script = asset('view.js');
    const style = asset('theme.css');
    return asset('page.html')
        .replace('APP_HASH', digest(script))
        .replace('CSS_HASH', digest(style))
        .replace('/*STYLE*/', () => style)
        .replace('/*APP*/', () => script)
        .replace('<!--DATA-->', () => data);
}

if (import.meta.main) {
    try {
        const [file, output, base, head, flag, git, ...extra] = process.argv.slice(2);
        const explore = base === '--explore';
        check(file && output && !extra.length && (explore ? !head : sha(base) && sha(head))
            && (flag === undefined || (flag === '--git' && git && !explore)),
            'Expected input.json output.html followed by --explore or base-sha head-sha [--git absolute-path].');
        const input = JSON.parse(readFileSync(file, 'utf8').replace(/^\uFEFF/, ''));
        const addedFiles = git ? gitAdditions(git, base, head) : [];
        writeFileSync(output, render(input, { base, head, explore, addedFiles }), { flag: 'wx', mode: 0o600 });
    } catch (error) {
        console.error(error.message);
        process.exitCode = 1;
    }
}
