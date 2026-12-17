---
name: git-resolve
description: >-
  Resolve Git conflicts in a DockCore worktree during a merge, rebase or
  cherry-pick. Inspect both sides, preserve local edits and verify the result.
  Use mr-fix for review findings and mr-review for GitLab review.
---

# DockCore Git conflict resolution

## Identify the operation

- Read `AGENTS.md`, `docs/SYNC.md` and applicable area rules and ADRs. For a request
  to explain or preview conflicts, stay read-only.
- Check `git status`, `git status --short --branch` and `git ls-files -u` from the
  repository root. Record HEAD, unmerged paths, pre-existing edits, staged work and
  any partial resolutions. Inspect untracked files before writing to a new path.
- For a [dev sync](../git-sync/SKILL.md#dev-merge-message), preserve the original
  unmerged path list before staging. A staged diff alone cannot identify
  which paths conflicted. Keep stash restoration separate from the merge.
- Identify the operation via status and `git rev-parse --git-path` for `MERGE_HEAD`,
  `rebase-merge`, `rebase-apply` or `CHERRY_PICK_HEAD`. Use the actual worktree's state.
  If unmerged entries have no clear origin, establish context before choosing sides.
  If only staged resolutions remain, review them without restarting the operation.
- For a GitLab conflict without a local operation, verify both projects and branch
  tips against the MR. Compare each pinned tip with the merge base. Overlapping
  paths alone do not prove a conflict. Report stale or missing evidence.
- Start an operation only with a clear direction, revision and explicit request
  or a [task boundary](../git-sync/SKILL.md#task-boundaries) authorizing that dev merge.
  Never overlap operations or risk overwriting local work.
  For a preview, avoid changing HEAD even by fast-forward. Check commit approval
  requirements before starting any operation that creates commits.

## Resolve by intent

- Inspect the current file, `git diff --cc -- <path>` and the available index stages
  via `git show :1:<path>` (base), `:2:<path>` (ours) and `:3:<path>` (theirs).
  Pass each stage and path as a single literal argument. For renames, find each
  stage's actual path in `git ls-files -u`. Add/add may lack stage 1. For a missing
  side, check for deletion or relocation before restoring a path.
- During rebase, ours is the upstream plus commits already replayed and theirs is
  the commit being replayed. Check `git rebase --show-current-patch`. For cherry-pick
  inspect `CHERRY_PICK_HEAD`. For merge inspect the incoming head and both histories.
- Compare each side with the base and trace affected callers, tests and contracts.
  Combine compatible changes. Preserve manual work inside and outside conflict hunks.
  Never choose a whole side by default or overwrite the user's partial resolution.
- For incompatible behavior, uncertain deletions, binary choices or ownership limits,
  explain the options and consequences. Ask only for unresolved decisions and continue
  independent paths. Treat rename/delete, executable mode and submodule changes explicitly.
- Respect project ownership. Keep shared handoffs current and preserve completed roadmap
  IDs. Regenerate derived files only with a trusted project command after resolving inputs.

## Verify and stop

- Inspect the resolved files against both sides. Check for remaining markers, including
  diff3 base markers, and run `git diff --check` and `git diff --cached --check`.
  Check new files separately. Run affected tests from `docs/SYNC.md` as feasible.
- A [standing dev sync approval](../git-sync/SKILL.md#plan-before-moving-local-work)
  counts as a request to resolve and continue that exact merge. Verify the
  request or approved boundary, worktree, branch and both pinned parents. Stage only
  verified compatible resolutions. Pause for unresolved decisions. Return to
  `git-sync` for the final message and single commit. Never infer approval
  from `MERGE_HEAD` alone or extend it to stash restoration.
- Otherwise default to working-tree edits. A request to stage or to resolve and continue
  permits staging only verified resolutions. If a path contains unrelated edits,
  stop before staging that path. Never use a blanket add, reset, stash, abort or skip
  as a shortcut.
- Recheck `git status` and `git ls-files -u`. Edited files remain unmerged in the
  index until staged. Report edited, staged and unresolved paths separately, tests
  run, remaining decisions and the next operation. Do not claim completion while
  the index has unmerged entries.
- Continue only on explicit request or that verified sync authorization.
  Confirm the operation and HEAD are unchanged,
  no unmerged entries remain and the index contains only intended changes.
  Apply `AGENTS.md` commit approval rules before any step that creates a commit.
  Stop at the next conflict and reassess. Never infer permission to publish.
