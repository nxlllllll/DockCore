# Local verification

## Select checks before considering reuse

For each intended revision, include the task changes through that step, both
sides of moves, deletions and new files. Review staged and unstaged content
separately. Start with MR path rules and job commands in `.gitlab-ci.yml`,
area instructions and `docs/SYNC.md`. Combine all applicable rows.

| Change | Required coverage |
| --- | --- |
| .NET sources, tests or shared build inputs | Restore, check formatting without edits, Release build and all solution tests in Release |
| Android | `:core-common:test`, both Android debug unit test suites and debug app assembly |
| `contracts/**` | Full .NET and Android checks |
| Paths in `.infra_changes`, including skill scripts and mutation helpers | [Infrastructure checks](../../../tools/verify-infra.sh) for Compose, skills and mutation fixtures |
| `.gitlab-ci.yml` | Validate CI configuration and all three verify jobs |
| Agent workflows | Local [skill-review](../skill-review/SKILL.md), metadata, links and affected helper scenarios |
| Documentation | Accuracy, links and affected consumers |

Trace consumers beyond path rules, including build scripts, generators,
fixtures, directory scans and shared configuration. Add full checks for each
additional affected platform. For example, `:core-sdui` tests scan Kotlin
sources in `:app` and `:core-common` too. If impact is unclear, include the plausible consumers.
Keep specific regression, reproduction and acceptance checks from the calling
workflow. A focused test cannot replace full platform coverage.

## Match previous evidence

Compare the proposed revision with the inputs actually tested. Capture a
baseline before running checks and confirm relevant inputs stayed stable
through completion. For each required check reuse a local result only when
all of the following hold.

1. The check succeeded. Verify the command, configuration, target, filters,
   expected test discovery and results against reliable output or reports.
   Account for skipped tasks. Accept a build tool's up-to-date or cached result
   only with evidence of a matching successful check. An interrupted run,
   missing tests or a newer unexplained failure invalidates the affected result.
2. The relevant file contents, paths, modes and file set match. Include tests,
   build inputs, untracked sources, relevant ignored files and generated inputs.
   For a clean checkout, compare the relevant Git trees and confirm the files
   on disk match. For local edits, compare the base plus the complete changes
   by content, including binary files. Use existing Git or filesystem tools.
   Account separately for inputs outside Git and any checkout transformations.
   HEAD, status, timestamps, file lists and a task note alone cannot prove a match.
3. The toolchain, resolved dependencies, environment and external conditions
   that affect the check still match. Include Git metadata if consumed.
   Reassess after a restart, branch update or hook. Keep secrets out of records.
4. The result covers the intended step on its actual predecessors. Exclude
   later changes and unrelated edits that could influence it. Compare the
   proposed index content with what ran, including partially staged files.
   A passing final tree alone cannot verify earlier commits.

Staging unchanged bytes or editing a commit message can preserve evidence.
A change to any platform input requires its full verification again. For a
docs-only edit, check the docs and establish whether any build reads them.
If evidence is insufficient, rerun the affected checks. Never reuse results
for inherently live checks or to dismiss evidence of flakiness. Honor a request
for a fresh run. Respect read-only limits and report gaps when a check cannot
run or the required revision cannot be isolated. Never claim readiness with gaps.

## Run and report

Run independent resource-intensive builds and test processes sequentially by
default. Wait for one to finish before launching another. Preserve normal
build-tool scheduling and caching. Avoid routine clean builds, forced cache
resets or global changes to worker counts.

Always recheck the current diff and index, run `git diff --check` and
`git diff --cached --check` and inspect untracked files separately. Preserve
tests, diagnostics and hooks. Separate defects from environment limitations.
Report which checks ran, which were reused and why, and any missing evidence.
Keep a concise [local record](task-state.md#record) when the mode allows it.
Local results never replace current GitLab CI, review, approval or merge checks.
