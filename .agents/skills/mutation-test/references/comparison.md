# Compare target and source mutations

Use one [normalized v1 model](result-model.md) per side and module. Keep both
models, raw artifacts and comparison together outside the checkout. Verify the
project, current target and source SHAs, [job](../../shared/gitlab.md), engine
settings, test selection and discovery first. Recheck both refs before publishing
conclusions. If either moved, report stale evidence and stop the comparison.
Analysis grants no permission to run scans or publish.

## Inputs

Use a trusted [compare.mjs](../scripts/compare.mjs) with Node.js supporting
`import.meta.main`, or apply the same rules using equivalent local tools.
Run the [offline tests](../scripts/compare.test.mjs) with `node --test`.

```text
node .agents/skills/mutation-test/scripts/compare.mjs base.json head.json <target-sha> <source-sha> [comparison.json]
```

- Supply both full SHAs from the independently verified refs. For CI also supply
  the module's original `comparison.json`. Check job and pipeline IDs against GitLab.
  The script checks file selections, Mutato selectors and [PIT targets](pit.md#gitlab-ci).
- For local pairs record `run.revision`, `version`, `scope` and an ordered `options`
  string array containing the effective operators, targets and test filters.
  Include `sdk` for Mutato or `runtime` and `variant` for PIT as strings.
  Include the JVM and compiler versions in the PIT runtime profile. Never fill
  missing metadata from a different run.
- For historical local data only, replace both SHAs with `--explore`. This
  allows missing provenance and labels usable output `Exploratory`. Never use
  it to bypass a failed MR comparison or establish a change on the current MR.

## Read the result

On nonzero exit discard stdout and report the input error. On success parse one
JSON object with `schemaVersion: 1`. Its `base` and `head` are run records.
`Unavailable` has null counts and explains the gaps in `issues`. Failed, empty,
unselected or incompatible runs give no transitions. For a `Partial` job limit
conclusions to the overlap. Report `unmapped` inputs, missing classes and one-sided files.
Even `Complete` can contain ambiguous sites or inconclusive verdicts.

Each row contains zero-based `base` and `head` index arrays into the two models'
`mutations` lists. `counts` counts groups by `kind`. Retain both original sets of
totals and inspect test evidence on each side. Never match by test ID or row order.

- Match path, operator and description. Mutato also requires the replacement
  and span columns. PIT requires class, method, descriptor, indexes and blocks.
- `Exact` uses coordinates in identical LF-normalized source. `Source` follows a
  unique unchanged block of complete lines across edits. `Bytecode` requires
  unchanged source and the same generated PIT line. It gives no Kotlin span.
- Duplicates and repeated fragments in edited files are `Ambiguous`. Missing PIT
  files or unreliable generated lines stay `Unresolved`. A file selected only
  on one side of a scoped SDK or paired PIT job is `OutsideScope`. Keep these gaps separate.

| Target to source | Killed | Survived | NoCoverage |
|---|---|---|---|
| Killed | Stable | Regression | LostCoverage |
| Survived | Improved | Inherited | LostCoverage |
| NoCoverage | Covered | Weak | Uncovered |

Other paired verdicts are `Inconclusive`. A target-only site is `Missing`.
A source-only site is `NewSurvivor` or `New`. Renames, rewritten lines and
recompiled instructions can break a match. Inspect both sides before claiming
a newly introduced gap or a fix. Prioritize regressions, lost coverage and
new survivors for [independent verification](../SKILL.md#verify-a-candidate).
Engine transitions alone establish no defect or merge verdict.

Use the [offline HTML report](html-report.md) to present verified inputs,
scope gaps and independent observations across modules.
