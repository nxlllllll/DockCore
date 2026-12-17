import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { readFileSync } from 'node:fs';
import { test } from 'node:test';
import { fileURLToPath } from 'node:url';

const script = fileURLToPath(new URL('./description.mjs', import.meta.url));
const templatePath = new URL('../../../../.gitlab/merge_request_templates/Default.md', import.meta.url);
const template = readFileSync(templatePath, 'utf8');

const start = '<!-- dockcore:manual:start -->';
const end = '<!-- dockcore:manual:end -->';
const emptyNotes = '## Manual Notes\n\n' + start + '\n\n' + end;

function run(input, exitCode = 0) {
    const result = spawnSync(process.execPath, [script], { input: JSON.stringify(input), encoding: 'utf8' });
    assert.equal(result.status, exitCode, result.stderr);
    if (exitCode !== 0) {
        assert.equal(result.stdout, '');
        return result.stderr;
    }
    return JSON.parse(result.stdout);
}

const original = run({ current: '', generated: 'Original' }).description;
const proposed = run({ current: '', generated: 'Proposed' }).description;
const first = { mode: 'update', current: original, generated: 'Proposed', lock_version: 0 };
const previous = { current: original, lock_version: 0 };

const brief = '## Summary\n\nFix a typo in the guide.\n\n## Verification\n\nChecked the rendered guide.';
const detailed = [
    '## Summary\n\nSeparate API and asset requests.',
    '## Architecture Decisions\n\nUse distinct clients to isolate credentials at the cost of a second client.',
    '## Known Limitations\n\nAn interrupted command may be delivered twice.',
    '## Verification\n\nChecked request routing. Replay behavior is untested.'
].join('\n\n');

test('the template and generated description end in the same empty Manual Notes section', () => {
    assert.deepEqual(template.match(/^## .+$/gm), [
        '## Summary', '## Motivation', '## Changes', '## Architecture Decisions', '## Breaking Changes',
        '## Known Limitations', '## Review Focus', '## Verification', '## Related', '## Manual Notes'
    ]);
    assert.ok(template.replaceAll('\r\n', '\n').trimEnd().endsWith(emptyNotes));
    assert.equal(original, 'Original\n\n' + emptyNotes);
    assert.equal(run({ current: template, generated: brief }).description, brief + '\n\n' + emptyNotes);
});

test('legacy descriptions, obsolete hashes and edits outside the markers are fully replaced', () => {
    const legacy = '<!-- dockcore:mr-submit sha256=' + 'a'.repeat(64) + ' -->\nOld\n<!-- /dockcore:mr-submit -->';
    const edits = ['Unmarked text', legacy, 'Before\n' + original + '\nAfter', original.replace('Original', 'Edit')];
    for (const current of edits) {
        assert.equal(run({ ...first, current }).payload.description, proposed);
    }
});

test('preserves only the marked region verbatim across section changes and repeated updates', () => {
    const notes = start + '\r\n\n### Follow-up  \r\n\r\n- [ ] Check café 🧪\n\n' + end;
    const current = 'Old heading\r\n' + notes + '\r\nObsolete text';
    const expected = body => (body + '\n\n## Manual Notes\n\n').replaceAll('\n', '\r\n') + notes;
    const long = run({ ...first, current, generated: detailed }).payload.description;
    assert.equal(long, expected(detailed));
    assert.deepEqual(run({ ...first, current: long, generated: detailed }), { status: 'unchanged' });
    assert.equal(run({ ...first, current: long, generated: brief }).payload.description, expected(brief));
});

test('incomplete, duplicated, reversed or damaged markers never produce a write', () => {
    for (const current of [
        start, end, end + '\n' + start, original + '\n' + original, start + '\n' + original,
        original + '\n' + end, original.replace('manual:start', 'manual:begin'),
        original.replace('manual:end', 'Manual:end'), original.replace(start, '  ' + start),
        start + 'Inline content' + end, original + '\n<!-- dockcore:manual:broken -->'
    ]) {
        assert.deepEqual(run({ ...first, current }), { status: 'conflict', reason: 'invalid-manual-markers' });
        assert.match(run({ current, generated: brief }, 1), /Invalid Manual Notes markers/);
    }
});

test('generated content cannot inject notes, a duplicate heading or reserved markers', () => {
    for (const generated of [start, end, emptyNotes, '## Manual Notes\n\nInjected', 'dockcore:mr-submit', '  ']) {
        run({ ...first, generated }, 1);
    }
});

test('descriptions can document CI directives without changing the commit or title policy', () => {
    const generated = 'Document `[skip ci]` and `[ci-skip]`.';
    const result = run({ ...first, generated });
    assert.equal(result.status, 'ready');
    assert.ok(result.payload.description.includes(generated));
});

test('preview keeps its original contract and never prepares a PUT', () => {
    assert.deepEqual(run({ current: original, generated: 'Proposed' }), { changed: true, description: proposed });
    assert.deepEqual(run({ current: original, generated: 'Original' }), { changed: false, description: original });
});

test('version zero is valid and only description and lock_version go into the request', () => {
    assert.deepEqual(run({ ...first, title: 'Untouched', squash: true }), {
        status: 'ready', payload: { description: proposed, lock_version: 0 }
    });
});

test('missing, negative, unsafe and non-integer versions cannot produce a payload', () => {
    for (const version of [undefined, null, false, '0', -1, 0.1, Number.MAX_SAFE_INTEGER + 1]) {
        assert.deepEqual(run({ ...first, lock_version: version }), { status: 'deferred', reason: 'invalid-version' });
    }
});

test('a retry keeps the latest notes, including additions, edits and deliberate clearing', () => {
    const edited = original.replace(start, start + '\nNew note');
    const prior = { current: edited, lock_version: 1 };
    for (const [current, snapshot] of [
        [edited, previous], [edited.replace('New note', 'Updated note'), prior],
        [original, prior], [edited, { current: 'Legacy MR', lock_version: 0 }]
    ]) {
        assert.deepEqual(run({ ...first, current, previous: snapshot, lock_version: 2 }), {
            status: 'ready', payload: { description: current.replace('Original', 'Proposed'), lock_version: 2 }
        });
    }
});

test('a retry stops if the marker pair disappears or becomes malformed during a write', () => {
    for (const current of ['', 'Author only', start, original + '\n' + end]) {
        const result = run({ ...first, current, previous, lock_version: 1 });
        assert.equal(result.status, 'conflict');
        assert.equal('payload' in result, false);
    }
});

test('matching desired content is a no-op even if another writer already published it', () => {
    assert.deepEqual(run({ ...first, current: proposed }), { status: 'unchanged' });
    assert.deepEqual(run({ ...first, current: proposed, previous, lock_version: 1 }), { status: 'unchanged' });
});

test('a retry requires the previous snapshot and a newer version', () => {
    for (const prior of [null, {}, previous, { current: original, lock_version: 3 }]) {
        assert.deepEqual(run({ ...first, previous: prior }), { status: 'deferred', reason: 'invalid-retry' });
    }
});

test('invalid input never emits an update', () => {
    run({ ...first, mode: 'unknown' }, 1);
    run({ ...first, current: null }, 1);
});

test('paths in notes survive an update and generated paths stay stable', () => {
    const current = start + '\r\n/api/sdui/actions returns 200\r\n' + end;
    const generated = '/merge/requests\nGET /health\n`/approve`';
    const result = run({ ...first, current, generated });
    assert.equal(result.status, 'ready');
    assert.ok(result.payload.description.includes('/api/sdui/actions returns 200\r\n'));
    assert.ok(result.payload.description.includes(generated.replaceAll('\n', '\r\n')));
    const saved = { ...first, current: result.payload.description, generated, lock_version: 1 };
    assert.deepEqual(run(saved), { status: 'unchanged' });
});

test('preview and update report the generated input line before trimming or adding markers', () => {
    for (const mode of ['preview', 'update']) {
        const input = { ...first, mode, generated: '\n\n/api/sdui/actions\n/assign @private-user' };
        assert.deepEqual(JSON.parse(run(input, 1)), {
            status: 'blocked', reason: 'possible-quick-action', source: 'generated', line: 4, command: '/assign'
        });
    }
});

test('a command in existing author text blocks both the first attempt and a recomposed retry', () => {
    const current = start + '\r\n  /approve\r\n' + end;
    for (const input of [{ ...first, current }, { ...first, current, previous, lock_version: 1 }]) {
        assert.deepEqual(JSON.parse(run(input, 1)), {
            status: 'blocked', reason: 'possible-quick-action', source: 'current', line: 2, command: '/approve'
        });
    }
});

test('a bare single segment must be formatted by the author or generator before sending', () => {
    assert.equal(JSON.parse(run({ ...first, generated: '/health' }, 1)).command, '/health');
    const generated = '`/health`';
    const result = run({ ...first, generated });
    assert.equal(result.status, 'ready');
    assert.ok(result.payload.description.includes(generated));
});
