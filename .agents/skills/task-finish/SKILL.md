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

## Self-check

- Match each acceptance criterion to evidence. Review normal and failure paths,
  boundaries, tests, project style, architecture and relevant lifecycle concerns.
- Trace public API changes to consumers. For SDUI inspect the specification and
  fixtures in `contracts/sdui/v1/`, both serializers and compatibility.
- Check for secrets, debug code, generated artifacts, IDE files, conflict markers
  and unintended changes. Report sensitive locations without exposing values.

## Verify only affected areas

Select the union of checks for the task's changed paths, including both sides
of renames. Use the current MR path rules and verify jobs in `.gitlab-ci.yml`
and the local setup in `docs/SYNC.md`. Run each affected platform's **full**
verification once per relevant revision. Skip unrelated platforms.

| Change | Local checks |
| --- | --- |
| .NET projects, tests or shared .NET build inputs | Restore, verify formatting without edits, Release build and all solution tests |
| Android | Both debug unit test suites and debug app assembly from `android/` |
| `contracts/**` | Full .NET and Android checks |
| Deployment or `.env.example` | Both Compose configuration checks |
| `.gitlab-ci.yml` | Validate CI configuration and all three verify jobs |
| Agent workflows | Local [skill-review](../skill-review/SKILL.md), metadata, links and affected helper scenarios |
| Documentation | Accuracy, links and applicable consumers |

Use `git diff --check` and `git diff --cached --check`. Check untracked files
separately. Confirm test discovery and results. Distinguish failures from missing
tools or unavailable dependencies. Never weaken tests, suppress errors or bypass
hooks. If unrelated edits affect the result, verify the intended snapshot in
isolation when possible or report the gap.

## Agree on corrections

In Finish mode, list each issue with a stable number, location, impact, proposed
change and verification plan. Include formatting, tests and documentation fixes.
Ask which fixes to apply and **wait for explicit approval of each item**. One
reply may select multiple numbered fixes. A request to finish or commit alone
does not authorize any correction.

Apply only approved items. Preserve rejected and undecided items in the report.
Use check-only formatters until a specific formatting change is approved.
Reinspect the diff and rerun affected checks after changes. Seek approval for
new findings or changed scope. Continue independent checks while awaiting decisions.

## Record progress

Only in Finish mode, after acceptance criteria and required checks pass, record
verified progress as required by `AGENTS.md`. Re-read each shared file before editing it.
Add only completed roadmap IDs to `DEFAULT_DONE`. Update `docs/SYNC.md` with
actual status, next steps, changed parameters and actionable handoffs. Preserve
parallel work. Limit routine tracking to this task's completion and handoff.
Propose any other documentation corrections individually and wait for approval.
Record architectural decisions only after explicit agreement. Verify changed
documentation and repeat the diff checks before reporting readiness.

## Report readiness

Use the first applicable status and report in the user's language:

- **BLOCKED** — a confirmed blocker, required check exposing a defect or unresolved conflict.
- **PARTIAL** — work remains, evidence is incomplete or an environment issue
  such as a missing SDK prevented verification, even if the command exited with an error.
- **READY** — scope complete, acceptance criteria demonstrated and required checks passed.

Lead with outstanding issues. Summarize evidence, checks run, skips and tracking
changes. Separate optional suggestions from blockers. State what remains before
completion. In Check only mode stop here.

## Prepare the commit

1. In Finish mode, recheck the final diff and identify the exact pending files
   and hunks. If nothing remains, report that. Suggest separate commits for
   independent changes. For incomplete work disclose gaps before proposing a
   partial commit, and only propose one when requested.
2. Show the exact Hybrid message per `AGENTS.md`. Use concise English, a lowercase
   imperative header of at most 72 characters and past-tense `[+]`, `[=]`, `[-]`
   bullets as applicable. Omit roadmap IDs.
3. **Wait for explicit approval of the commit message and scope.** Approval of
   the idea or individual fixes never grants commit permission.
4. After approval, recheck branch, HEAD, index and content. Reassess drift and
   renew approval for changed scope or message. Stage only approved changes.
   Verify the exact commit contents. If unrelated staged work cannot be safely
   isolated, stop before committing. Never use blanket staging or disable hooks.
5. Verify the resulting commit and remaining local changes. Never push or
   open an MR without a separate request. For requested publication use
   [mr-submit](../mr-submit/SKILL.md).
