import { createHash } from 'node:crypto';
import { readFileSync } from 'node:fs';

const templatePath = new URL('../../../../.gitlab/merge_request_templates/Default.md', import.meta.url);
const template = readFileSync(templatePath, 'utf8');
const marker = 'dockcore:mr-submit';
const block = /^<!-- dockcore:mr-submit sha256=([a-f0-9]{64}) -->\r?\n([\s\S]*?)\r?\n<!-- \/dockcore:mr-submit -->(?=\r?$)/m;

const normalize = text => text.replaceAll('\r\n', '\n');
const digest = text => createHash('sha256').update(normalize(text)).digest('hex');

function compose(current, generated) {
    const body = normalize(generated).trim();
    if (!body || body.includes(marker)) {
        throw new Error('Expected non-empty generated text without markers.');
    }
    if (/^[ \t]*\//m.test(body) || /^[ \t]*\//m.test(current)) {
        throw new Error('Possible GitLab quick action. Leave the description unchanged.');
    }

    const hash = digest(body);
    const eol = current.includes('\r\n') ? '\r\n' : '\n';
    const next = [
        `<!-- ${marker} sha256=${hash} -->`,
        body,
        `<!-- /${marker} -->`,
    ].join('\n').replaceAll('\n', eol);

    if (!current || normalize(current).trim() === normalize(template).trim()) {
        return next;
    }
    if (!current.includes(marker)) {
        return current + eol + eol + next;
    }

    const match = block.exec(current);
    if (!match || current.split(marker).length !== 3 || digest(match[2]) !== match[1]) {
        throw new Error('Edited or ambiguous MR section. Preserve the current description.');
    }
    if (match[1] === hash) {
        return current;
    }
    return current.slice(0, match.index) + next + current.slice(match.index + match[0].length);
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
    const description = compose(input.current, input.generated);
    console.log(JSON.stringify({ changed: description !== input.current, description }));
} catch (error) {
    console.error(error.message);
    process.exitCode = 1;
}
