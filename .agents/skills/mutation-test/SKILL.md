---
name: mutation-test
description: >-
  Challenge DockCore tests with realistic implementation mistakes. Run Mutato
  for .NET or PIT for Android and Kotlin/JVM, analyze mutation reports and
  independently reproduce suspect mutants. Use for mutation testing or coverage
  of a specific regression. Leave ordinary test runs and GitLab review decisions
  to their own workflows.
---

# DockCore mutation testing

Determine which observable regression could escape the existing tests. Return
evidence and the smallest useful regression case to the caller.

## Choose the input

- For a behavior, fix or diff, [design a mutation](references/mutation-strategies.md)
  from the contract and its callers. No engine or existing report is required.
- For an authorized scan, select the scope before execution. Use
  [Mutato for .NET](references/mutato.md) or [PIT for Android and Kotlin/JVM](references/pit.md).
  An existing report or a request for analysis alone does not authorize a new scan.
- For a supplied report or one available for the requested run, [triage the results](references/reports.md).
  Use the [common result model](references/result-model.md) for recorded Mutato or PIT runs.
  For a pair, [compare the target and source](references/comparison.md) before selecting probes.
  Follow up on suspicious results even when the score looks good.
- Design an additional probe when a consequential behavior is missing from the report.
  Avoid repeating a mutation already verified on the same inputs.

Pin the requested revision or local snapshot, including relevant edits, test
selection, build configuration and runtime. Inherit the caller's scope and
permissions. Keep analysis-only requests static. In an MR review, only its lead
may run an already permitted probe. Return evidence to that review without
starting another review, publishing findings, changing CI or operating a gate.

## Verify a candidate

Keep the engine verdict, static prediction and independent observation separate.
For a material survivor, disputed result or suspect kill, perform the following
check when execution is permitted. Prior independent evidence can be reused
under [matching verification inputs](../shared/verification.md#match-previous-evidence)
only for the same edit, baseline, tests and runtime.

1. Specify the distinguishing input, expected effect and assertion before running.
   If the mutation or relevant platform cannot be reproduced safely, explain the
   limitation and continue with static analysis.
2. Before any build, engine run or replay, follow [execution safeguards](references/execution.md).
   Use one private copy per experiment and run heavy jobs sequentially. If isolation,
   resource limits or process ownership cannot be enforced, stay with static analysis.
3. Use the ordinary test runner in a fresh process. Confirm a clean passing
   baseline, expected discovery and a nonempty selection. Change one production
   behavior only. Keep tests, fixtures and configuration identical. Rebuild the
   affected code and verify the runner loads it. Establish reachability from
   coverage or a concrete trace through a discovered test and its input.
4. Include tests outside the engine's selection when checking a suspected miss.
   For shared or cached state use a fresh process and the affected suite on
   both versions. Never count the same engine report as independent confirmation.
5. Record the command, selected tests, status and relevant assertion. Always
   [close the experiment](references/execution.md#close-the-experiment) and report
   cleanup separately. Keep proposed tests separate from the existing suite's result.

## Interpret the evidence

| Result | Required evidence |
|---|---|
| Killed | The expected regression fails a test and the clean rerun passes. |
| Survived | Tests passed, the change ran and an observable difference is possible. |
| NoCoverage | Evidence shows the selected tests never exercised the site. |
| Equivalent | A contract or reachable-state argument rules out observable differences in scope. |
| Invalid | The mutation itself prevents compilation or loading on a valid baseline. |
| Inconclusive | Evidence is missing or unstable, including timeouts, resource failures and unrelated failures. |

Use "predicted" for reasoning alone. Preserve unverified report labels as
reported. Missing coverage data does not establish NoCoverage. Passing tests
alone do not establish equivalence. If independent results disagree with a
report, explain the discrepancy and the limits of each run.

## Report

For an authorized mutation analysis with normalized runs, assemble the
[offline HTML report](references/html-report.md) locally unless the caller
requests text only. Keep independent checks separate from engine transitions.

Lead with the most consequential confirmed gap. Link the source location,
show the input and broken outcome, name the existing test or missing assertion
and propose the smallest test that distinguishes the behaviors. Combine
mutations exposing the same gap. Separate tool discrepancies, skipped probes
and remaining uncertainty. A clean result is valid.

A survivor alone proves neither a production defect nor a reason to block a
merge. Apply no score threshold. Leave implementation, commits and publication
to the originating workflow.
