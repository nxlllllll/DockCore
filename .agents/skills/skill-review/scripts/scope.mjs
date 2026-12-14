import { execFileSync } from 'node:child_process';
import { realpathSync } from 'node:fs';
import { isAbsolute, relative, sep } from 'node:path';

const [gitPath, ...refs] = process.argv.slice(2);
if (!gitPath || !isAbsolute(gitPath)) throw new Error('Supply a trusted absolute Git path.');
const git = realpathSync.native(gitPath);
const fromRoot = relative(realpathSync.native('.'), git);
if (!isAbsolute(fromRoot) && !fromRoot.startsWith('..' + sep)) {
    throw new Error('Git must be installed outside the checkout.');
}

// Use both sides of moves, even when Git would classify them as a single rename.
function pathsFrom(...args) {
    const output = execFileSync(git, args, { encoding: 'utf8' });
    return output.split('\0').filter(Boolean);
}

const local = refs.length === 1 && refs[0] === '--worktree';
if (!local && (refs.length !== 2 || !refs.every(ref => /^[a-f0-9]{40}$/i.test(ref)))) {
    throw new Error('Supply full diff base and head SHAs, or --worktree for a local review.');
}
if (execFileSync(git, ['rev-parse', '--show-prefix'], { encoding: 'utf8' }).trim()) {
    throw new Error('Run from the repository root.');
}

const diff = [
    'diff', '--name-only', '-z', '--no-renames', '--no-ext-diff', '--no-textconv',
    '--ignore-submodules=none',
];
const paths = new Set(pathsFrom(...diff, ...(local ? ['HEAD'] : refs), '--'));
let staged;
if (local) {
    // The working copy can match HEAD while the index still contains a change.
    staged = pathsFrom(...diff, '--cached', 'HEAD', '--');
    for (const path of staged) {
        paths.add(path);
    }
    for (const path of pathsFrom('ls-files', '-z', '--others', '--exclude-standard')) {
        paths.add(path);
    }
}

const skills = [];
const companion = [];
const other = [];
for (const path of paths) {
    if (path.startsWith('.agents/skills/') || path === '.agents/mcp_config.json' ||
        path === 'AGENTS.md' || path === 'android/AGENTS.md') {
        skills.push(path);
    } else if (path === 'docs/SYNC.md' || /^\.gitlab\/merge_request_templates\/[^/]+\.md$/.test(path)) {
        companion.push(path);
    } else {
        other.push(path);
    }
}

let scope = 'standard';
if (skills.length > 0) {
    scope = other.length ? 'mixed' : 'skills';
}
console.log(JSON.stringify({ scope, skills, companion, other, staged }));
