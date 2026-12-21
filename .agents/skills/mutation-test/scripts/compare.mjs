import { readFileSync } from 'node:fs';
import { isDeepStrictEqual as equal } from 'node:util';

const transitions = {
    Killed:     { Killed: 'Stable',   Survived: 'Regression', NoCoverage: 'LostCoverage' },
    Survived:   { Killed: 'Improved', Survived: 'Inherited',  NoCoverage: 'LostCoverage' },
    NoCoverage: { Killed: 'Covered',  Survived: 'Weak',       NoCoverage: 'Uncovered' }
};

function requireValue(condition, message) {
    if (!condition) throw new Error(message);
}

const text = value => typeof value === 'string' && value.length > 0;
const strings = value => Array.isArray(value) && value.every(text);
const sha = value => text(value) && /^[a-f0-9]{40}$/.test(value);

export function validateModel({ schemaVersion, run, mutations, counts, sources }) {
    requireValue(schemaVersion === 1 && text(run?.scope) && Array.isArray(mutations), 'Expected a v1 model.');
    const supported = run.engine === 'Mutato' ? run.module === 'DockCore.Sdk'
        : run.engine === 'PIT' && [':app', ':core-sdui', ':core-common'].includes(run.module);
    requireValue(supported, 'Unsupported engine or module.');
    if (!['Complete', 'Empty'].includes(run.status)) {
        requireValue(['NoSelection', 'Failed', 'Partial', 'Incompatible'].includes(run.status)
            && counts === null && !mutations.length, 'Invalid incomplete model.');
        return;
    }
    requireValue(text(run.version) && text(run.sha256) && /^[a-f0-9]{64}$/i.test(run.sha256)
        && run.count === mutations.length
        && (run.status === 'Empty') === !mutations.length, 'Invalid run metadata.');
    const totals = { Killed: 0, Survived: 0, NoCoverage: 0, Invalid: 0, Skipped: 0, Inconclusive: 0 };
    for (const row of mutations) {
        requireValue(text(row.status) && Object.hasOwn(totals, row.status) && text(row.operator)
            && text(row.rawStatus) && typeof row.description === 'string', 'Invalid mutation.');
        totals[row.status]++;
        if (row.location.mapping === 'UnresolvedFile') {
            requireValue(run.engine === 'PIT' && text(row.bytecode?.class), 'Invalid unresolved class.');
        } else {
            const path = row.location.path;
            requireValue(text(path) && Object.hasOwn(sources, path) && typeof sources[path].text === 'string',
                'Missing source.');
        }
    }
    requireValue(equal(counts, totals), 'Inconsistent mutation totals.');
}

function verifyPitSelection({ run, mutations }, record) {
    const prefix = 'android/' + run.module.slice(1) + '/src/main/';
    requireValue(['Changed', 'Full'].includes(run.scope) && run.files.every(path => path.startsWith(prefix))
        && strings(run.missing) && run.missing.every(path => run.files.includes(path))
        && strings(run.targets), 'Invalid PIT selection.');
    if (!['Complete', 'Empty'].includes(run.status)) return;
    const targets = new Set(run.targets);
    requireValue(targets.size && Number.isInteger(run.baselineTests) && run.baselineTests > 0,
        'Missing PIT targets or baseline tests.');
    requireValue(mutations.every(row => targets.has(row.bytecode?.class)), 'Class outside PIT selection.');
    requireValue(record.status !== 'Complete' || !run.missing.length, 'Incomplete PIT class resolution.');
}

function verifyPair(left, right, { base, head, record, explore }) {
    const a = left.run;
    const b = right.run;
    requireValue(a.engine === b.engine && a.module === b.module, 'Different engines or modules.');
    if (!explore) {
        requireValue(sha(base) && sha(head) && a.revision === base && b.revision === head,
            'Missing or stale revision. Check the target and source SHAs.');
    }
    const ci = [a, b].some(run => run.pipeline != null || run.job != null);
    if (!ci && !record) return;
    requireValue(!explore && ci && record, 'Expected a pinned CI comparison record.');
    for (const [side, model] of [['base', left], ['head', right]]) {
        const run = model.run;
        requireValue(record[side] === run.revision && ['engine', 'module', 'scope', 'pipeline', 'job']
            .every(k => text(run[k]) && record[k] === run[k]), 'Wrong comparison record or job.');
        if (record.status === 'Failed') continue;
        requireValue(strings(run.files) && equal(run.files, record.selection?.[side]), 'Wrong file selection.');
        if (run.engine === 'PIT') verifyPitSelection(model, record);
        if (run.engine === 'PIT' || run.scope === 'Changed') {
            const selected = new Set(run.files);
            if (run.engine === 'PIT') for (const path of run.missing) selected.delete(path);
            requireValue(Object.keys(model.sources).every(path => selected.has(path)), 'Source outside selection.');
        }
    }
    if (record.status !== 'Failed') {
        requireValue(strings(record.selection?.unmapped), 'Missing scope evidence.');
        if (record.status === 'Complete') {
            requireValue(equal(a.files, b.files) && !record.selection.unmapped.length
                && a.status === 'Complete' && b.status === 'Complete', 'Inconsistent complete comparison.');
        }
    }
}

// CI passes each selected SDK file separately. Compare the common scope only after
// verifying these arguments against the selection on the corresponding side.
function profile(run, record) {
    if (!record || run.engine !== 'Mutato' || run.scope !== 'Changed' || !strings(run.options)) return run.options;
    const selectors = run.files.flatMap(path => ['--files', path.split('/').at(-1)]);
    const cut = run.options.length - selectors.length;
    requireValue(cut >= 0 && equal(run.options.slice(cut), selectors)
        && !run.options.slice(0, cut).includes('--files'), 'Wrong Mutato selectors.');
    return run.options.slice(0, cut);
}

function limitations(a, b, { record, explore }) {
    const issues = [];
    if (record && !['Complete', 'Partial'].includes(record.status)) issues.push('Comparison: ' + record.status);
    if (a.status !== 'Complete') issues.push('Base: ' + a.status);
    if (b.status !== 'Complete') issues.push('Head: ' + b.status);
    if (issues.length) return issues;
    const fields = a.engine === 'PIT' ? ['runtime', 'variant'] : ['sdk'];
    for (const key of ['version', 'scope', ...fields]) {
        if (a[key] !== b[key] || (!explore && !text(a[key]))) issues.push('Missing or different ' + key);
    }
    const before = profile(a, record);
    const after = profile(b, record);
    if (!equal(before, after) || (!explore && !(strings(before) && before.length))) {
        issues.push('Missing or different options');
    }
    if (!record && !equal(a.files, b.files)) issues.push('Different file selection');
    return issues;
}

// Preserve complete source lines and columns. A repeated line in an edited
// file is ambiguous even if the engine only emitted one of the occurrences.
function site(row, file, pit) {
    const { start, end, mapping, reportedLine } = row.location;
    const { lines, unchanged } = file;
    if (pit && mapping === 'UnresolvedLine') {
        return unchanged && Number.isInteger(reportedLine)
            ? { match: 'Bytecode', anchor: [reportedLine] } : null;
    }
    const last = pit ? start : end;
    const valid = point => Number.isInteger(point?.line) && point.line >= 1 && point.line <= lines.length
        && (pit || (Number.isInteger(point.column) && point.column >= 1
            && point.column <= lines[point.line - 1].length + 1));
    requireValue(mapping === (pit ? 'ReportedLine' : 'Span') && valid(start) && valid(last), 'Invalid source range.');
    if (pit) {
        requireValue(reportedLine === start.line, 'Inconsistent PIT line.');
    } else {
        requireValue(start.line < last.line || (start.line === last.line && start.column <= last.column),
            'Reversed Mutato span.');
    }
    const columns = pit ? [] : [start.column, last.column];
    if (unchanged) return { match: 'Exact', anchor: [start.line, last.line, ...columns] };

    const fragment = '\n' + lines.slice(start.line - 1, last.line).join('\n') + '\n';
    const repeated = file.contents.some(s => s.indexOf(fragment) !== s.lastIndexOf(fragment));
    return { match: 'Source', anchor: [fragment, ...columns], repeated };
}

function operation(row, pit) {
    const common = [row.operator, row.description];
    if (!pit) {
        requireValue(typeof row.replacement === 'string', 'Missing Mutato replacement.');
        return [...common, row.replacement];
    }
    const code = row.bytecode;
    const numbers = list => Array.isArray(list) && list.every(i => Number.isInteger(i) && i >= 0);
    requireValue(text(code?.class) && text(code.method) && text(code.descriptor)
        && numbers(code.indexes) && code.indexes.length && numbers(code.blocks), 'Incomplete PIT identity.');
    return [...common, code.class, code.method, code.descriptor, code.indexes, code.blocks];
}

function groupSites(left, right, record) {
    const pit = left.run.engine === 'PIT';
    const groups = new Map();
    // A missing file on one side also weakens claims about new survivors on the other.
    const unresolved = new Set();
    if (pit) {
        for (const model of [left, right]) {
            for (const row of model.mutations) {
                if (row.location.mapping === 'UnresolvedFile') unresolved.add(row.bytecode.class);
            }
        }
    }
    for (const [side, model, other] of [['base', left, right], ['head', right, left]]) {
        const files = new Map();
        const selected = record && (pit || model.run.scope === 'Changed') ? new Set(other.run.files) : null;
        if (selected && pit) for (const path of other.run.missing) selected.delete(path);
        model.mutations.forEach((row, index) => {
            const path = row.location.path;
            let position;
            if (!pit || !unresolved.has(row.bytecode?.class)) {
                if (!files.has(path)) {
                    const source = model.sources[path].text;
                    const peer = Object.hasOwn(other.sources, path) ? other.sources[path].text : '';
                    files.set(path, {
                        lines: source.split('\n'), unchanged: source === peer,
                        contents: [source, peer].map(s => '\n' + s + '\n')
                    });
                }
                position = site(row, files.get(path), pit);
            }
            const gap = !position ? 'Unresolved' : selected && !selected.has(path) ? 'OutsideScope' : null;
            const key = gap ? [side, index] : [path, position.match, position.anchor, operation(row, pit)];
            const id = JSON.stringify(key);
            if (!groups.has(id)) {
                groups.set(id, {
                    base: [], head: [], match: gap ? null : position.match, gap, repeated: position?.repeated
                });
            }
            groups.get(id)[side].push(index);
        });
    }
    return groups.values();
}

function classify(group, before, after) {
    if (group.gap) return group.gap;
    if (group.repeated || group.base.length > 1 || group.head.length > 1) return 'Ambiguous';
    if (!after) return 'Missing';
    if (!before) return after.status === 'Survived' ? 'NewSurvivor' : 'New';
    return transitions[before.status]?.[after.status] ?? 'Inconclusive';
}

export function compare(left, right, options) {
    validateModel(left);
    validateModel(right);
    verifyPair(left, right, options);
    const { record, explore } = options;
    const issues = limitations(left.run, right.run, options);
    const result = {
        schemaVersion: 1, base: left.run, head: right.run, status: 'Unavailable',
        issues, unmapped: [...(record?.selection?.unmapped ?? [])], counts: null, rows: []
    };
    if (record && record.status !== 'Failed' && left.run.engine === 'PIT') {
        for (const side of ['base', 'head']) {
            for (const path of result[side].missing) result.unmapped.push(side + ': ' + path);
        }
    }
    if (issues.length) return result;

    result.status = explore ? 'Exploratory' : record?.status ?? 'Complete';
    result.counts = {};
    for (const group of groupSites(left, right, record)) {
        const { base, head, match } = group;
        const kind = classify(group, left.mutations[base[0]], right.mutations[head[0]]);
        result.counts[kind] = (result.counts[kind] ?? 0) + 1;
        result.rows.push({ kind, base, head, match });
    }
    return result;
}

function read(path) {
    return JSON.parse(readFileSync(path, 'utf8').replace(/^\uFEFF/, ''));
}

if (import.meta.main) {
    try {
        const [left, right, base, head, record, ...extra] = process.argv.slice(2);
        const explore = base === '--explore';
        requireValue(left && right && !extra.length && (explore ? !head : sha(base) && sha(head)),
            'Expected base.json head.json followed by --explore or base-sha head-sha [comparison.json].');
        const options = { base, head, explore, record: record && read(record) };
        console.log(JSON.stringify(compare(read(left), read(right), options)));
    } catch (error) {
        console.error(error.message);
        process.exitCode = 1;
    }
}
