---
name: task-process
description: >-
  Implement, verify and explain one agreed DockCore change or approved MR or
  CI fix. Resume a walkthrough or revise the current step after discussion.
  Use task-start for a new plan and task-finish for readiness or commit preparation.
---

# DockCore task processing

## Recover active work

Follow `AGENTS.md`, area rules and the current conversation. Check the agreed
plan, branch, HEAD, index, working changes and [local state](../shared/task-state.md#resume).
Resume at the first unfinished action. Answer standalone questions without
writes. During an active walkthrough continue at the next file or open issue.
Never restart implementation just because the user says "continue".

For MR or CI fixes, require the originating workflow's approval for the specific
fix. Keep its IDs, snapshot checks and restrictions. Skip branch setup. For
other work, use [task-start](../task-start/SKILL.md) if the plan or checkout
still needs preparation. Stop on conflicting edits or a changed premise and
explain what needs reconciling. Preserve unrelated work.

## Establish the current step

Briefly name the outcome, affected components, acceptance check and next
boundary. Choose the smallest change that can be explained, tested and committed
on its own with its tests and required documentation. Respect dependencies.
Approval of several steps alone does not authorize working through them in one batch.

Before editing the next independent step, apply the
[task boundary](../git-sync/SKILL.md#task-boundaries) even in an authorized batch.
For a start or resume, reuse a just-completed `task-start` sync in the same
handoff if its branch, HEAD and checkout still match. If entering directly,
perform the applicable boundary check here. A pause for discussion alone
never starts a new step. For approved MR or CI fixes, preserve the original
evidence and revalidate the fix against the updated checkout before editing.

## Evaluate implementation choices

Reuse agreed decisions. For a new consequential choice, compare viable options
under the engineering discussion rules in `AGENTS.md`. Trace actual callers,
contracts and failure paths. Explain the preferred option, its main drawback
and what would change the recommendation. Agree on material changes before editing.

## Implement the agreed change

[Record](../shared/task-state.md#record) the step as `active`. Inspect existing
patterns and consumers first. Implement the agreed behavior and its tests.
For a defect, reproduce the trigger before the fix where practical. Keep
unrelated cleanup and speculative abstractions out of the change.

## Handle unexpected findings

- During implementation, correct your own imports, compile errors, formatting
  and test mechanics within the agreed behavior. Preserve the assertions and
  coverage. Report consequential corrections in the walkthrough.
- A different contract, public API, architecture, dependency, expected result
  or test guarantee needs agreement. For example, replacing an identity assertion
  with value equality changes the guarantee even if it makes the test pass.
- Report unrelated defects separately. If one prevents progress, explain the
  failure and options before expanding scope. Continue safe independent checks.
- During final checks, MR fixes or CI corrections, retain the originating
  workflow's item-by-item approval rules. Never recast a new finding as cleanup.

## Verify the implementation

Inspect the complete step diff, including new files, against the agreed outcome.
Use [self-check](../task-finish/SKILL.md#self-check) and
[local verification](../shared/verification.md) without entering Finish mode.
Capture the baseline before checks. Include the originating workflow's checks
and retest the original trigger. Keep evidence for later commit preparation.
For stacked edits verify [each intended revision](../task-finish/SKILL.md#verify-commit-boundaries).
If a passing combined tree is the only evidence, report the isolation gap.

On failure or missing evidence, report the gap and what was checked. Correct
only within scope and recheck. If progress requires a decision or an unavailable
prerequisite, record `blocked` and pause. Mark `verified` only after checks pass.

## Explain the implementation

Give a [walkthrough](references/implementation-walkthrough.md) before moving on.
Cover behavior, every changed file, their interaction, checks and residual risks.
Record `discussing`, the parts covered and unresolved questions. Even in an
explicit batch, leave a readable summary for every step.

## Discuss the result

Pause for discussion by default. Answer questions and assess objections before
editing. For an agreed revision, return to `active`, repeat affected checks and
explain the delta. Update coverage when an earlier explanation becomes stale.
A combined request to implement and prepare a commit permits both in order.
Keep the walkthrough visible even if the user requests both together.

## Save progress and continue

Update local state after decisions and at pauses. Outside an explicit batch,
finish discussion and reach a commit decision before another independent step.
For requested preparation use [task-finish](../task-finish/SKILL.md). Wait for
approval of the exact scope and message before committing. A deferred commit
stays pending. Deferral alone does not start another step.

If the user explicitly authorizes several steps in sequence, continue within
that batch after each verified walkthrough. Record separate commit boundaries
as you go, including hunks in shared files. Pause on material choices or blockers.
Return to the originating workflow for its report and any requested follow-up.
Implementation grants no commit, push, review, thread resolution or merge permission.
