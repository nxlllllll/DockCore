// One bounded observation. No launch, GitLab access or background process.
import { randomUUID } from 'node:crypto';
import { lstatSync, mkdirSync, readFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { setTimeout as sleep } from 'node:timers/promises';

const directory = id => join(tmpdir(), 'dockcore-review-' + id);

function readResult(file, id, project, iid, sha) {
    const info = lstatSync(file, { throwIfNoEntry: false });
    if (!info) return;
    if (!info.isFile() || info.size > 1024 * 1024) return { state: 'invalid' };
    let result;
    try {
        result = JSON.parse(readFileSync(file, 'utf8').replace(/^\uFEFF/, ''));
    } catch (error) {
        if (error instanceof SyntaxError) return { state: 'partial' };
        throw error;
    }
    if (result?.requestId !== id || result.project !== project ||
        String(result.mrIid) !== iid || result.headSha !== sha) {
        return { state: 'mismatch' };
    }
    return { state: 'received', result };
}

async function observe([id, project, iid, sha, ...extra]) {
    if (id === 'prepare' && project === undefined) {
        const requestId = randomUUID();
        mkdirSync(directory(requestId), { mode: 0o700 });
        return { requestId, resultPath: join(directory(requestId), 'result.json') };
    }
    if (!/^[0-9a-f]{8}-(?:[0-9a-f]{4}-){3}[0-9a-f]{12}$/.test(id) ||
        !/^[^/\s]+(?:\/[^/\s]+)+$/.test(project) ||
        !/^[1-9]\d*$/.test(iid) || !/^[0-9a-f]{40}$/.test(sha) || extra.length) {
        throw new Error('Expected prepare or <request-id> <project> <iid> <head-sha>');
    }
    const dir = directory(id);
    if (!lstatSync(dir).isDirectory()) throw new Error('Invalid handoff directory');
    const file = join(dir, 'result.json');
    const deadline = performance.now() + 15000;
    for (;;) {
        const data = readResult(file, id, project, iid, sha);
        if (data && data.state !== 'partial') return data;
        if (performance.now() >= deadline) return data ?? { state: 'waiting' };
        await sleep(500);
    }
}

console.log(JSON.stringify(await observe(process.argv.slice(2))));
