import { readFileSync } from 'node:fs';
import { findQuickAction } from '../../shared/scripts/gitlab-content.mjs';

const manualToken = /dockcore\s*:\s*manual/i;
const manualBlock = /^<!-- dockcore:manual:start -->\r?\n[\s\S]*?^<!-- dockcore:manual:end -->(?=\r?$)/m;

function inspectNotes(text) {
    const tokens = text.split(manualToken).length - 1;
    if (tokens === 0) return {};
    const match = tokens === 2 && manualBlock.exec(text);
    if (!match) return { conflict: 'invalid-manual-markers' };

    // Carry the entire marked region verbatim, including whitespace and mixed line endings.
    return { block: match[0] };
}

function compose(current, generated, notes) {
    const body = generated.trim();
    if (!body || manualToken.test(body) || /^##\s+Manual Notes\s*$/im.test(body)
        || body.includes('dockcore:mr-submit')) {
        throw new Error('Expected generated text without Manual Notes or reserved markers.');
    }

    const eol = current.includes('\r\n') ? '\r\n' : '\n';
    const prefix = (body + '\n\n## Manual Notes\n\n').replace(/\r?\n/g, eol);
    const block = notes.block ?? ['<!-- dockcore:manual:start -->', '', '<!-- dockcore:manual:end -->'].join(eol);
    return prefix + block;
}

const validVersion = value => Number.isSafeInteger(value) && value >= 0;

function checkContent(text, source) {
    const action = findQuickAction(text);
    if (action) {
        return { status: 'blocked', reason: 'possible-quick-action', source, ...action };
    }
}

function prepare({ current, generated, mode = 'preview', lock_version, previous }) {
    if (mode !== 'preview' && mode !== 'update') throw new Error('Unknown description mode.');

    const notes = inspectNotes(current);
    if (notes.conflict) {
        if (mode === 'preview') throw new Error('Invalid Manual Notes markers. Preserve the current description.');
        return { status: 'conflict', reason: notes.conflict };
    }

    // Report line numbers in the original inputs, before trimming or adding markers.
    const blocked = checkContent(current, 'current') ?? checkContent(generated, 'generated');
    if (blocked) return blocked;

    const description = compose(current, generated, notes);
    const unsafeResult = checkContent(description, 'description');
    if (unsafeResult) return unsafeResult;
    if (mode === 'preview') return { changed: description !== current, description };
    if (description === current) return { status: 'unchanged' };
    if (!validVersion(lock_version)) return { status: 'deferred', reason: 'invalid-version' };

    // Use the latest notes on retry. Do not silently restore a section removed during the write.
    if (previous !== undefined) {
        if (typeof previous?.current !== 'string' || !validVersion(previous.lock_version)
            || lock_version <= previous.lock_version) {
            return { status: 'deferred', reason: 'invalid-retry' };
        }
        const before = inspectNotes(previous.current);
        if (before.conflict || (before.block && !notes.block)) {
            return { status: 'conflict', reason: 'lost-manual-markers' };
        }
    }

    return { status: 'ready', payload: { description, lock_version } };
}

let input;
try {
    input = JSON.parse(readFileSync(0, 'utf8'));
} catch {
    console.error('Expected JSON on stdin.');
    process.exit(1);
}
if (typeof input?.current !== 'string' || typeof input.generated !== 'string') {
    console.error('Expected current and generated strings.');
    process.exit(1);
}
try {
    const result = prepare(input);
    if (result.status === 'blocked') {
        console.error(JSON.stringify(result));
        process.exitCode = 1;
    } else {
        console.log(JSON.stringify(result));
    }
} catch (error) {
    console.error(error.message);
    process.exitCode = 1;
}
