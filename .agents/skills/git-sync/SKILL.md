---
name: git-sync
description: >-
  Sync DockCore branches with dev while preserving local commits and uncommitted
  work. Use at approved task boundaries, for updates to dev or the current
  topic, divergence checks or an explicitly requested rebase. Use git-resolve
  for active conflicts and mr-submit for publication.
---

# DockCore Git synchronization

## Select the scope

- **Compare** — fetch and report divergence only. For a strictly offline or
  read-only request, use existing refs and state that freshness is unverified.
- **Update dev only** — an explicit local `dev` update, including update-dev-only
  from `task-start`, leaves the topic intact. On `dev` itself, fast-forward only.
- **Sync the current branch** — on a working topic, "pull the latest dev"
  (including the equivalent Russian request) or "sync this branch from dev"
  refreshes `dev` and integrates the pinned `origin/dev` tip into that topic.
  Default to merge. Rebase only on explicit request. Clarify unclear targets.
- Respect narrower requests. Never push, open an MR, delete branches, change remote
  configuration or integrate a topic branch into `dev` or `master`. Never update `master` here.

## Task boundaries

Follow the sync procedure below at these points. Respect narrower requests.

| Trigger | Action |
| --- | --- |
| Approved start or return to implementation after a break | For a new branch refresh dev only and branch from the fetched SHA. For existing work sync the verified task topic. |
| Next agreed independent step | After the previous discussion and commit decision, sync before editing. Include deferred commits and authorized batches. |
| Whole-task finish | Sync before final verification. Recheck freshness before reporting READY. |
| Direct user request | Apply [the requested scope](#select-the-scope) immediately. |

Count one handoff between skills as one boundary. A question, walkthrough,
plan, self-check, correction within a step or isolated commit preparation
does not trigger a sync. Never update during read-only work, reviews or
pinned reproductions. Preserve the originating workflow's restrictions.

1. Verify the approved task, worktree and branch before an automatic update.
   Fetch and pin the current tip even if the last boundary found no changes.
   Reuse a fetch made for this exact boundary while its pin is current.
   If dev history was rewritten or the operation would change a pinned
   MR or CI investigation, stop and reassess. Never update another worktree.
2. Before moving a dirty checkout, account for **every** staged, unstaged
   and untracked change. For current-task edits use the [stash procedure](#preserve-integrate-and-restore).
   On unrelated, concurrent or uncertain work pause before stashing or
   integrating. Never move edits from a previous task onto a new branch.
   If HEAD already contains the fetched tip, leave local edits in place.
   On partial stash restoration keep the recovery SHA and pause before
   the next step. Never fold restored edits into the sync commit.
3. After integration verify restoration and confirm the pinned tip is an
   ancestor of HEAD. Re-read changed instructions, shared files, decisions
   and contracts. Reassess the plan, pending commit boundaries and
   [verification inputs](../shared/verification.md#match-previous-evidence).
   Explain material changes and agree on any revised approach before editing.
4. Report the fetched SHA, outcome and any gaps. [Record](../shared/task-state.md#record)
   them for the current task. On failure preserve recovery evidence and
   stop dependent work. A cached ref or local record cannot prove freshness.

## Pin the starting state

1. Read `AGENTS.md` and `docs/SYNC.md`. From the repository root inspect `git status`,
   `git worktree list --porcelain`, the current branch, HEAD, upstream and both origin
   URLs. Redact credentials. [Verify the GitLab project](../shared/gitlab.md#identify-dockcore)
   before fetching. Avoid the mirror. Offline comparisons use local refs only.
2. Record staged and unstaged diffs separately, untracked paths and content, existing
   stash IDs and any active operation. Keep private data local. Stop integration on
   detached HEAD, ambiguous refs or an unfinished operation. Never edit another
   worktree. For existing conflicts use [git-resolve](../git-resolve/SKILL.md).
3. Record the previous `origin/dev` tip if available. Unless offline or
   read-only, fetch `dev` and any relevant published upstream with
   `--no-tags --no-prune --no-recurse-submodules`. Use explicit remote-tracking
   destinations. Stop on fetch errors. Pin full SHAs and merge bases.
   For automatic updates require the previous known dev tip to be an
   ancestor of the new one. Check the last task pin too when available.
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

- **Standing approval** under `AGENTS.md` applies to a direct request to sync
  the current working topic or an authorized [task boundary](#task-boundaries).
  Each required integration covers one local two-parent
  merge of the pinned `origin/dev` into that topic using the exact
  [dev merge message](#dev-merge-message), including its optional conflict line.
  Show the message without asking again. Other workflow triggers, comparisons,
  dev-only updates and isolated commit preparation grant no such approval.
  Exclude protected, shared, release and long-lived branches. For other
  permitted merges or different text obtain explicit approval of the exact
  message before stashing or starting. Reconfirm any change outside the template.
- For rebase, identify the commits to replay, explain any published history rewrite
  and obtain approval for the exact replay messages before starting. Keep a named
  recovery ref at the original tip. Disable automatic stashing and updates to other
  branch refs. Never rewrite protected branches.
- Recheck branch, HEAD, source, worktrees and local edits after waiting and before
  integration. Reassess drift. Never reuse approval for a different message or scope.

## Dev merge message

Use this Hybrid message for a divergent merge of the pinned `origin/dev`
into the current topic. Fast-forwards and no-ops create no commit.

```text
chore(repo): merge dev into <branch>

[=] merged the latest dev changes into <branch>
[=] resolved merge conflicts in <paths>
```

- Substitute the exact short local branch name, including its prefix.
  Pin the template before integration. Show the proposed message without
  the optional line before stashing or starting the merge.
- Omit the final line for a clean merge. Capture actual unmerged paths
  with `git diff --name-only --diff-filter=U -z` before staging resolutions.
  List unique repository-relative paths in ordinal order, separated by `, `.
  Show the final message after resolution. Exclude predicted overlaps,
  cleanly merged files and later stash restoration conflicts.
- Treat all substitutions as literal data. Never interpolate shell commands.
  If a name is unsafe or ambiguous, the conflict list is incomplete or
  the header violates `AGENTS.md`, propose a safe alternative for explicit
  approval. Never silently shorten or alter a branch name.

## Preserve, integrate and restore

1. Protect ignored paths, dirty submodules and untracked files from overwrites.
   Check incoming file and directory collisions before stashing. Stop if a local
   path would be lost or could not be restored in place. For dirty work
   requiring integration, use `git stash push --include-untracked -m <unique-label>`.
   Find the unique entry by label and original first parent, record its full
   object ID and confirm a clean index and worktree. Stop if uncertain.
   Never assume the latest entry belongs to this worktree.
2. Execute the planned operation. Never use an implicit pull, squash or hard reset.
   For a divergent merge use
   `git merge --no-ff --no-commit --no-autostash --no-overwrite-ignore <source>`.
   On conflicts go to step 3 before committing. Otherwise stop on any error.
   Before a merge commit verify the original branch and HEAD, sole `MERGE_HEAD`
   equal to the pinned source, no unmerged entries and only intended changes
   staged. Apply the [CI skip checks](../shared/gitlab.md#ci-skip-checks) to
   the final message including conflict paths. Commit once with the approved
   text and recheck the stored `%B`. Report any hook drift, preserve recovery
   steps below and halt dependent work. Never amend automatically.
3. For conflicts use [git-resolve](../git-resolve/SKILL.md#verify-and-stop).
   Pass the original request, branch, pinned parents and conflict paths.
   For a resolved dev merge, show the final text and complete step 2
   from its pre-commit checks. Never restart the merge.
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
  For a merge commit verify the exact message and ordered parents (original HEAD,
  pinned source). Report any mismatch without amending or resetting.
  For a rebase compare the replayed range with the original. Check `git status`,
  `git ls-files -u`, conflict markers, `git diff --check` and `git diff --cached --check`.
  Run affected project checks for manual resolutions. Identify pre-existing issues.
- Report branch and SHA before and after, pinned source, incoming count, strategy,
  dev status, restored work, conflicts and checks in the user's language. For partial
  results list remaining actions and recovery IDs. Never claim unverified restoration.
