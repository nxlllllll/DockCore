---
name: task-finish
description: >-
  Check whether a DockCore task is complete, wrap up local work or prepare a
  commit and its message. Recognize informal requests in the user's language.
  Get approval for each correction. Use mr-review for GitLab reviews and
  mr-submit for publication.
---

# DockCore task completion

## Choose the mode

Use one agent for this local self-check. Follow the conversation and the user's scope.

- **Check only** — for completeness questions, verify and report. Leave project
  files, tracking, the Git index and history untouched. Honor stricter read-only
  requests by skipping commands that write artifacts and reporting the gap.
- **Finish** — for requests to wrap up or prepare a commit, check readiness,
  propose any corrections, update verified progress and prepare a commit message.
  **Ask before each correction.** Commit approval is a separate decision.
- **Message only** — inspect the requested changes and draft the message, then
  stop. Do not edit, build, stage or claim readiness.

When [task-process](../task-process/SKILL.md) uses the self-check and verification
sections during implementation, return the evidence to that step. Do not enter
Finish mode, update shared progress or prepare a commit on that basis.

## Establish scope and evidence

1. Read `AGENTS.md`, `docs/SYNC.md`, applicable ADRs in `docs/DECISIONS.md` and
   area rules, including `android/AGENTS.md` before Android work. Respect ownership.
2. Recover the agreed goal and acceptance criteria. For a roadmap item, check
   its `desc` and `proof` in `docs/dockcore-roadmap.html`. Use the actual request
   for other work. Never invent IDs or requirements.
3. Record branch, HEAD, active operations and the relevant task base. Inspect
   task commits from the merge base, `git diff --cached`, `git diff` and
   `git ls-files --others --exclude-standard` separately. Read new files and
   both sides of moves. Include deletions, configuration and dependency changes.
4. Distinguish the whole task from the pending commit. Keep unrelated work
   separate, including hunks in the same file. Resolve scope ambiguity before
   editing or staging. Report unfinished Git operations and unmerged paths.

For **whole-task Finish** only, apply the [finish boundary](../git-sync/SKILL.md#task-boundaries)
before self-check and verification. Rebuild the scope on the updated checkout.
Keep incoming dev changes separate from task commits. Skip automatic sync in
Check only, Message only, an intermediate step and standalone commit preparation.

## Self-check

- Match each acceptance criterion to evidence. Review normal and failure paths,
  boundaries, tests, project style, architecture and relevant lifecycle concerns.
- Trace public API changes to consumers. For SDUI inspect the specification and
  fixtures in `contracts/sdui/v1/`, both serializers and compatibility.
- Check for secrets, debug code, generated artifacts, IDE files, conflict markers
  and unintended changes. Report sensitive locations without exposing values.

## Verify only affected areas

Apply [local verification](../shared/verification.md) to the requested scope
and each proposed commit. Determine full coverage before checking prior results.
Reassess after corrections, tracking edits and changes to the proposed index.

## Agree on corrections

In Finish mode, list each issue with a stable number, location, impact, proposed
change and verification plan. Include formatting, tests and documentation fixes.
Ask which fixes to apply and **wait for explicit approval of each item**. One
reply may select multiple numbered fixes. A request to finish or commit alone
does not authorize any correction.

Apply only approved items. Preserve rejected and undecided items in the report.
Use check-only formatters until a specific formatting change is approved.
Reinspect the diff and repeat checks whose inputs changed or are uncertain.
Seek approval for new findings or changed scope. Continue independent checks
while awaiting decisions.

## Verify commit boundaries

In Finish mode check each proposed revision before recording completion or
reporting READY. For a single step, report readiness for that step only.

1. Compare the final diff with the agreed steps. Prepare **one commit per
   independent change**, including review and CI fixes. Keep its regression
   tests and required docs together. Split shared files by hunk. Combine
   inseparable edits only when splitting would break an intermediate revision.
   Explain the dependency.
2. Verify each revision on top of its predecessors without later or unrelated
   edits. [Compare tested inputs](../shared/verification.md#match-previous-evidence)
   before reusing results. If isolation is unavailable, state
   the gap and report PARTIAL for unverified revisions. A passing final tree
   alone cannot prove an earlier commit works.

## Record progress

Only in Finish mode, after acceptance criteria and required checks pass, record
verified progress as required by `AGENTS.md`. Re-read each shared file before editing it.
Keep each unfinished step at its actual [checkpoint](../shared/task-state.md#step-states).
Add only completed roadmap IDs to `DEFAULT_DONE`. Update `docs/SYNC.md` with
actual status, next steps, changed parameters and actionable handoffs. Preserve
parallel work. Limit routine tracking to this task's completion and handoff.
Propose any other documentation corrections individually and wait for approval.
Record architectural decisions only after explicit agreement. Verify changed
documentation and repeat the diff checks before reporting readiness.

## Confirm final freshness

For whole-task Finish, after checks and tracking edits, fetch and pin dev
again using [git-sync](../git-sync/SKILL.md#pin-the-starting-state). Verify
the tested checkout and inputs still match. Require the current fetched tip
to be an ancestor of the task HEAD. Report readiness as of that observation.

If HEAD lacks the newly fetched tip, apply the finish boundary with that
pin. Re-read shared changes, reassess scope and
[repeat affected checks](../shared/verification.md)
on the restored checkout, including intended commits and tracking edits.
Reconfirm freshness afterwards. If another integration is needed, stop
and report both tips. For missing freshness evidence report PARTIAL unless
a confirmed blocker applies. Never interrupt a partially staged commit
sequence with a merge or silently change an approved task commit.

## Report readiness

Use the first applicable status and report in the user's language:

- **BLOCKED** — a confirmed blocker, required check exposing a defect or unresolved conflict.
- **PARTIAL** — work remains, evidence is incomplete or an environment issue
  such as a missing SDK prevented verification, even if the command exited with an error.
- **READY** — scope complete, acceptance criteria demonstrated, required checks
  passed and final freshness confirmed when applicable.

Lead with outstanding issues. Summarize evidence, checks run, skips and tracking
changes. Separate optional suggestions from blockers. State what remains before
completion. In Check only mode stop here.

In Finish mode, [record](../shared/task-state.md#record) `ready` for a step
only after discussion and a READY result for its intended revision. A check
result alone never grants commit approval. Explain any approved corrections
since the walkthrough before proposing a commit.

## Prepare the commit

1. In Finish mode, recheck the final diff. If nothing remains, report that.
   For incomplete work propose a partial commit only when requested.
2. List the exact files or hunks per verified commit in dependency order.
3. Show each exact Hybrid message per `AGENTS.md`. Use concise English, a lowercase
   imperative header of at most 72 characters and past-tense `[+]`, `[=]`, `[-]`
   bullets as applicable. Omit roadmap IDs. Apply the [CI skip checks](../shared/gitlab.md#ci-skip-checks)
   before proposing each message and again before committing.
4. **Wait for explicit approval of each message and scope.** One reply can
   approve several listed commits. Approval of fixes alone grants no commit
   permission. Leave unapproved changes pending. If a prerequisite is missing,
   hold dependent commits and explain why. If an independent commit is skipped,
   verify the remaining revisions against their actual parents.
5. Before each commit, recheck the branch, expected parent, index and content.
   Reassess drift and renew approval for a changed scope or message. Stage only
   that commit's approved changes and verify the exact diff. Stop if unrelated
   staged work cannot be isolated safely. Never use blanket staging or disable hooks.
6. Verify each resulting commit and remaining changes before continuing.
   Check the stored `%B` against the approved text and repeat the CI skip
   check. On unexpected hook edits stop further commits and publication.
   If hooks changed tested inputs, report the drift and reverify before
   relying on the result or proceeding with dependent commits.
   Record `committed` with its verified SHA. Report each SHA and pending work.
   Return to the agreed plan only within the user's authorization. Never push or
   open an MR without a separate request. For requested publication use
   [mr-submit](../mr-submit/SKILL.md).
