---
name: task-start
description: >-
  Choose, start or resume a DockCore development task. Recognize IDs, names and
  informal requests to move on, pick the next task or continue project work in
  the user's language. Propose the idea and wait for approval before any changes.
---

# DockCore task start

## Identify the intended work

- Follow intent across languages, including casual Russian phrasing. No task ID,
  exact wording or explicit skill invocation is required.
- Prefer an explicit task or title. For "let's keep going" or "what's next?",
  check the conversation first. Propose the next step in the active topic or
  agreed sequence. Resume an approved task within its existing scope.
  For an active MR, Git operation or other specific workflow, stay with it
  and preserve its existing permissions.
  Never jump to the roadmap just because the user said "next".
- Without a clear active task, use the current worktree, relevant handoff notes,
  ownership and prerequisites to recommend the next ready item. Avoid duplicating
  work underway in another session. If several choices are plausible, ask one
  focused question. Selecting an item alone does not approve an approach.

## Explore read-only

1. Read `AGENTS.md`, `docs/SYNC.md`, relevant decisions in `docs/DECISIONS.md` and
   area rules, including `android/AGENTS.md` before Android work.
2. Find the task in `docs/dockcore-roadmap.html`. Check its phase, area, title,
   `where`, `desc` and `proof`. For work outside the roadmap derive the goal and
   acceptance criteria from the request. Treat editor names in the roadmap as
   ownership hints. Choose the role by affected area. Never invent an ID.
3. Compare `DEFAULT_DONE` and handoffs with actual code, tests and recent commits.
   Identify missing prerequisites, completed work and remaining scope. Flag
   discrepancies. Do not treat numeric order as a dependency.
4. Inspect the current branch, HEAD, worktrees, known refs, active operations,
   staged, unstaged and untracked changes. Identify likely task branches and
   unrelated work. Check [local task state](../shared/task-state.md#resume)
   when resuming. State when remote freshness is unknown.
5. Check affected projects, public APIs, consumers and ownership. For SDUI inspect
   `contracts/sdui/v1/SPEC.md`, golden fixtures and both platforms. Surface ADR
   conflicts or cross-team decisions before proposing implementation.

## Agree on the idea

For an information-only question such as "what's next?", name the recommended
item and explain why. For a plan-only request, provide the plan. Stop in either
case without asking for implementation approval or starting work.

For a request to begin work, present a short proposal in the user's language,
even for simple tasks:

- Goal and user-visible result, with task ID and title when applicable.
- Compare viable approaches for material choices per `AGENTS.md`. Recommend
  one and distinguish project constraints from proposed defaults.
- Affected components, proposed branch or existing work to resume.
- For each independently useful change, name the outcome, dependencies, tests
  and intended commit. Keep a small, cohesive change as one step. Order prerequisites first.

Ask whether to implement this approach and **wait for explicit approval**.
Until approval, do not fetch, switch branches, stash, edit files or run builds.
A general request to move on is not approval. If the user revises the idea,
update the proposal and wait for agreement on the revision.

Reuse clear prior approval for the same task and approach. Reconfirm material
changes to scope or design.

## Prepare the checkout after approval

When resuming implementation on the verified task checkout, skip branch
creation and switching but still check dev. For an ongoing discussion,
return to [the walkthrough](../task-process/SKILL.md#discuss-the-result)
without syncing or preparing a new plan. Respect read-only requests.

1. Recheck the checkout and active operations. Preserve local changes. Never
   transfer unrelated work to the task branch or disturb another worktree.
2. Check local and remote branches for existing work. Resolve ambiguity before
   resuming a topic. Never create a duplicate or rebase implicitly. A clean status can hide
   ignored files. Use `--no-overwrite-ignore` on every switch, including
   `git switch --no-overwrite-ignore <branch>` for a verified local topic or
   `git switch --no-overwrite-ignore --track -c <branch> origin/<branch>`
   for a remote-only topic. On collision, stop and report the path. Preserve
   the local file and original HEAD. Never force, reset or retry without protection.
3. Use the [start boundary](../git-sync/SKILL.md#task-boundaries). For a new
   topic update dev only. For an existing topic sync it after verifying the
   checkout. Pin the fetched `origin/dev` SHA. Recheck prerequisites and earlier
   assumptions on that revision. Pause for renewed approval if the idea changes.
   Stop on a failed fetch or unsafe checkout.
4. Create a new topic branch only when needed. Use a concise English kebab-case
   name such as `feat/core-diagnostics-module`, `fixes/module-route-validation`
   or `chore/ai-skills`. Omit task IDs by default. Create from the pinned SHA
   with `git switch --no-overwrite-ignore --no-track -c <branch> <sha>`.
   Verify branch and HEAD after creating or resuming a topic.
5. Report the branch and base briefly. [Record the plan](../shared/task-state.md#record),
   update the task's `plan` entry in `docs/dockcore-roadmap.html` when the work maps to a
   roadmap item, and pass the verified dev SHA, resulting HEAD, agreed scope, dependencies
   and first unfinished action to
   [task-process](../task-process/SKILL.md).
   Use [task-finish](../task-finish/SKILL.md) for requested completion checks
   or commit preparation. Never infer commit or publication permission.
