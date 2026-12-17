import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { test } from 'node:test';
import { fileURLToPath } from 'node:url';
import { findQuickAction, validateCommitMessage, validateMergeRequestTitle } from './gitlab-content.mjs';

test('commit and title checks cover both orders and each CI skip separator', () => {
    for (const directive of ['[ci skip]', '[CI-SKIP]', '[Ci_Skip]', '[skip ci]', '[skip-CI]', '[SKIP_ci]']) {
        const text = 'fix(repo): example `' + directive + '`';
        const blocked = { status: 'blocked', reason: 'ci-skip', line: 1, directive };
        assert.deepEqual(validateMergeRequestTitle(text), blocked);
        assert.deepEqual(validateCommitMessage('subject\r\n\r\n' + text), { ...blocked, line: 3 });
    }
});

test('ordinary CI prose and near misses stay valid', () => {
    for (const text of ['skip CI', '[skip  ci]', '[skip-ci-lint]', 'ci.skip', '[ci]\n[skip]']) {
        assert.deepEqual(validateCommitMessage(text), { status: 'ok' });
    }
    assert.deepEqual(validateMergeRequestTitle('fix(ci): handle skip directives'), { status: 'ok' });
});

test('legacy review marker is not a CI skip directive', () => {
    assert.deepEqual(validateMergeRequestTitle('Title [skip-review]'), { status: 'ok' });
    assert.equal(validateMergeRequestTitle('[skip-review] [skip ci]').reason, 'ci-skip');
    assert.deepEqual(validateCommitMessage('Document [skip-review]'), { status: 'ok' });
});

test('rejects invalid input instead of silently checking only the first line', () => {
    for (const text of [null, '', '  ']) {
        assert.throws(() => validateCommitMessage(text));
        assert.throws(() => validateMergeRequestTitle(text));
    }
    assert.throws(() => validateMergeRequestTitle('Title\nsecond line'));
});

test('CLI validates full stdin and only reports the marker and location on a match', () => {
    const script = fileURLToPath(new URL('./gitlab-content.mjs', import.meta.url));
    const run = (kind, input) => spawnSync(process.execPath, [script, kind], { input, encoding: 'utf8' });
    const clean = run('title', 'Clean title\r\n');
    assert.equal(clean.status, 0);
    assert.deepEqual(JSON.parse(clean.stdout), { status: 'ok' });
    const blocked = run('commit', 'Subject\n\nPrivate content [skip ci]');
    assert.equal(blocked.status, 1);
    assert.deepEqual(JSON.parse(blocked.stdout), { status: 'blocked', reason: 'ci-skip', line: 3, directive: '[skip ci]' });
    assert.equal(blocked.stderr, '');
    assert.equal(run('title', 'Title\nsecond line\n').status, 1);
    assert.equal(run('invalid', 'title').status, 1);
});

test('multi-segment paths are safe even when the first segment is a command name', () => {
    for (const text of ['/api/sdui/actions returns 200', '/merge/requests', '  /docs/SYNC.md', '/api/']) {
        assert.equal(findQuickAction(text), null);
    }
});

test('inline examples, prose and HTTP methods are not command lines', () => {
    for (const text of ['`/health`', '  `/merge`', 'Use /approve in a note', 'GET /health', 'POST /api/sdui/actions']) {
        assert.equal(findQuickAction(text), null);
    }
});

test('known and unknown command-like tokens are blocked without a command registry', () => {
    for (const command of ['/merge', '/APPROVE', '/health', '/new_command-2', '/+1']) {
        assert.deepEqual(findQuickAction(command), { line: 1, command });
    }
});

test('reports the first match, counting a CRLF pair once and excluding arguments', () => {
    for (const eol of ['\n', '\r\n', '\r', '\u2028', '\u2029']) {
        const text = ['/merge/requests', '', '\t /assign\t@name', '/close'].join(eol);
        assert.deepEqual(findQuickAction(text), { line: 3, command: '/assign' });
    }
});

test('fenced or indented examples do not disable checking', () => {
    assert.deepEqual(findQuickAction('```text\n/merge\n```'), { line: 2, command: '/merge' });
    assert.deepEqual(findQuickAction('    /label `bug`'), { line: 1, command: '/label' });
});
