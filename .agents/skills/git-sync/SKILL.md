---
name: git-sync
description: >-
  Sync DockCore branches with dev while preserving local commits and uncommitted
  work. Use for updating dev, bringing dev into a topic branch, checking divergence
  or an explicitly requested rebase. Use git-resolve for active conflicts and
  mr-submit for publication.
---

# DockCore Git synchronization

## Select the scope

- **Compare** — fetch and report divergence only. For a strictly offline or
  read-only request, use existing refs and state that freshness is unverified.
- **Update dev** — "pull dev" refreshes local `dev` only. Leave the current topic intact.
- **Sync the current branch** — "sync" or "update this branch from dev" refreshes `dev`
  and integrates the pinned `origin/dev` tip into the current topic branch.
  Default to merge. Rebase only on explicit request.
- Respect narrower requests. Never push, open an MR, delete branches, change remote
  configuration or integrate a topic branch into `dev` or `master`. Never update `master` here.

## Pin the starting state

1. Read `AGENTS.md` and `docs/SYNC.md`. From the repository root inspect `git status`,
   `git worktree list --porcelain`, the current branch, HEAD, upstream and both origin
   URLs. Redact credentials. Verify the GitLab project before fetching. Avoid the mirror.
2. Record staged and unstaged diffs separately, untracked paths and content, existing
   stash IDs and any active operation. Keep private data local. Stop integration on
   detached HEAD, ambiguous refs or an unfinished operation. Never edit another
   worktree. For existing conflicts use [git-resolve](../git-resolve/SKILL.md).
3. Unless offline or read-only, fetch `dev` and any relevant published upstream with
   `--no-tags --no-prune --no-recurse-submodules`. Use explicit remote-tracking
   destinations. Stop on fetch errors. Pin full SHAs and merge bases.
4. Compare local dev and the topic separately with the fetched dev tip. Check
   `git rev-list --left-right --count <local>...<source>`, incoming commits and
   changed paths. Report unpublished commits or divergence from the topic upstream.
   Never merge that upstream implicitly. Check overlaps with local work and use
   `git merge-tree --write-tree` where available to anticipate conflicts.
   Skip object-writing commands such as `merge-tree --write-tree` in read-only mode.
   Stop here for comparisons.

## Refresh local dev

- Skip an equal tip. Create a missing `dev` at the pinned remote tip. If local dev is
  ahead or diverged, preserve it and report the difference. Never reset it.
- If another worktree holds `dev`, leave it alone. For an idle, behind `dev`, recheck
  worktree ownership and fast-forward without switching branches using
  `git fetch --no-tags --no-prune --no-recurse-submodules . <dev-sha>:refs/heads/dev`.
  Never force the update. Verify the resulting ref.
- If currently on `dev`, leave an ahead or divergent tip untouched and stop.
  For a behind tip use the working-tree safeguards below and fast-forward only.
  Stop after updating dev for a dev-only request or when already on dev.
- For a topic sync, use the fetched SHA even if local dev was skipped. Never import
  local-only dev commits. Report any skipped update separately.

## Plan before moving local work

| Relationship of HEAD to the pinned source | Action |
| --- | --- |
| Equal or already contains the source | No integration or stash |
| Strictly behind | Fast-forward with `git merge --ff-only --no-autostash --no-overwrite-ignore <source>` |
| Both sides have unique commits | Prepare a merge, or rebase if explicitly requested |
| Unrelated or incomplete history | Stop and establish the missing context |

- **Every project commit requires explicit approval of its exact message** under
  `AGENTS.md`, including technical merge commits. A sync request alone never grants
  this approval. Show the proposed Hybrid message before stashing or starting a
  divergent merge. Wait for approval. Fast-forwards create no commit.
- For rebase, identify the commits to replay, explain any published history rewrite
  and obtain approval for the exact replay messages before starting. Keep a named
  recovery ref at the original tip. Disable automatic stashing and updates to other
  branch refs. Never rewrite protected branches.
- Recheck branch, HEAD, source, worktrees and local edits after waiting and before
  integration. Reassess drift. Never reuse approval for a different message or scope.

## Preserve, integrate and restore

1. Protect ignored paths, dirty submodules and untracked files from overwrites.
   Check incoming file and directory collisions before stashing. Stop if a local
   path would be lost or could not be restored in place. For dirty work
   requiring integration, use `git stash push --include-untracked -m <unique-label>`.
   Find the unique entry by label and original first parent, record its full
   object ID and confirm a clean index and worktree. Stop if uncertain.
   Never assume the latest entry belongs to this worktree.
2. Execute the planned operation. For a divergent merge use
   `git merge --no-ff --no-commit --no-autostash --no-overwrite-ignore <source>`.
   Inspect the staged result and both parents. Commit only the approved merge with
   its exact message. Never use an implicit pull, squash or hard reset.
3. For conflicts use `git-resolve`. Respect its staging and continuation rules.
   While integration is incomplete, retain the stash and report the paused operation
   and recovery ID. Never apply saved work over unresolved integration conflicts.
4. After integration, or a failed attempt that left the original clean checkout
   unchanged, restore once with `git stash apply --index <stash-sha>`. On partial
   restoration, retain the stash. Inspect conflicts with `git-resolve` against the
   saved work and updated tree. Untracked collisions can leave no unmerged index
   entries. Compare with the stash's third parent and preserve both versions.
   Never retry blindly, pop or clear the stash list.
5. Verify the original edits, staging boundaries and untracked contents against
   the snapshot. Keep the recovery stash even after successful restoration.
   Report its full SHA, label and restoration status. Never drop it automatically.
   All worktrees share the stash list. Another process can change a selector between
   checking its SHA and deleting the entry.

## Verify and report

- Confirm the original branch, expected ancestry and preservation of local commits.
  For a rebase compare the replayed range with the original. Check `git status`,
  `git ls-files -u`, conflict markers, `git diff --check` and `git diff --cached --check`.
  Run affected project checks for manual resolutions. Identify pre-existing issues.
- Report branch and SHA before and after, pinned source, incoming count, strategy,
  dev status, restored work, conflicts and checks in the user's language. For partial
  results list remaining actions and recovery IDs. Never claim unverified restoration.
