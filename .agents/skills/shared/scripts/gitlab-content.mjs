import { readFileSync } from 'node:fs';

// Treat unknown command names as potentially active, even in fenced examples.
// A slash inside the first token identifies a path, e.g. /api/sdui/actions.
const commandAtStart = /^\s*(\/[a-z0-9_+-]+)(?=\s|$)/i;
const ciSkip = /\[(?:ci[ _-]skip|skip[ _-]ci)\]/i;
const lineBreak = /\r\n|[\n\r\u2028\u2029]/;

export function findQuickAction(text) {
    const lines = text.split(lineBreak);
    for (const [index, line] of lines.entries()) {
        const match = commandAtStart.exec(line);
        if (match) return { line: index + 1, command: match[1] };
    }
    return null;
}

function checkCiSkip(text) {
    const match = ciSkip.exec(text);
    if (!match) return { status: 'ok' };
    const line = text.slice(0, match.index).split(lineBreak).length;
    return { status: 'blocked', reason: 'ci-skip', line, directive: match[0] };
}

export function validateCommitMessage(message) {
    if (typeof message !== 'string' || !message.trim()) throw new Error('Expected non-empty commit text.');
    return checkCiSkip(message);
}

export function validateMergeRequestTitle(title) {
    if (typeof title !== 'string' || !title.trim() || lineBreak.test(title)) {
        throw new Error('Expected a single non-empty title line.');
    }
    return checkCiSkip(title);
}

if (import.meta.main) {
    try {
        const [kind, ...extra] = process.argv.slice(2);
        if (extra.length || !['commit', 'title'].includes(kind)) throw new Error('Expected commit or title.');
        const text = readFileSync(0, 'utf8');
        const result = kind === 'commit'
            ? validateCommitMessage(text)
            : validateMergeRequestTitle(text.replace(/\r?\n$/, ''));
        console.log(JSON.stringify(result));
        if (result.status !== 'ok') process.exitCode = 1;
    } catch (error) {
        console.error(error.message);
        process.exitCode = 1;
    }
}
