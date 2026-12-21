# Run PIT for Android and Kotlin/JVM

For an existing report start with [PIT triage](reports.md#pit). For authorized
local scans apply [execution safeguards](execution.md) before setup and through
cleanup. Run one module at a time in a fresh private copy.

## GitLab CI

Read [job eligibility and artifact paths](../../shared/gitlab.md#mutation-jobs)
before using CI data. The [runner](../../../../tools/mutations/android/run.sh)
requires both live tips to match the pipeline's diff base and source before and
after scanning. A stale target requires a fresh pair. Never mix jobs or branches.

The [Gradle init script](../../../../tools/mutations/android/pit.gradle) uses the
source catalog's PIT CLI for both exports, including targets without PIT plugins.
It runs the selected modules' JVM tests before mutation testing. Each scan uses
that export's unit test classpath, one worker and the default mutators. Device
tests and downstream callers are outside the measured scope.

- Changed selects edited production files and samples SDUI entry points for contract JSON.
  For JVM test edits, `:ciPitIndex` first indexes both exports sequentially.
  It follows method calls, constructors, field owners and lambda handles through
  local test helpers and production classes. Both scans use the union of reachable
  paths present in each export, including dependencies lost when a test was removed.
  Name hints supplement bytecode for inlined code. A test with no trace on an
  existing side remains in `unmapped` even if a name matched. Never expand to Full.
- This is static selection, not runtime coverage. Check interface dispatch,
  reflection, DI and cross-module callers separately. Inspect both revisions
  when a test disappears or the set of implementation classes changes.
- Full covers the three modules' main Kotlin and Java sources. For both scopes
  the class file's package and `SourceFile` identify compiled targets, including
  nested classes and Kotlin file facades.
- Expect one directory per affected module (`app`, `core-common`, `core-sdui`).
  Check `comparison.json`, then each side's `run.json` and `mutations.xml`.
  Verify `baselineTests`, exact binary `targets`, source `files` and unresolved
  `missing` files. A side without targets records `NoSelection` without XML.
  Check one-sided files and missing bytecode before drawing conclusions.

For offline harness checks run [test.sh](../../../../tools/mutations/android/test.sh)
with a POSIX shell, Git and JDK 25. Run [test.groovy](../../../../tools/mutations/android/test.groovy)
with Gradle's bundled `groovy.ui.GroovyMain` and the path to `pit.gradle` as its
argument. The shell test uses a local Git remote and a recording wrapper. The
Groovy test checks selection, directories, JARs, XML and metadata without a scan.

## Select production classes and tests

| Module | Baseline task | PIT task | Module test pattern |
|---|---|---|---|
| Kotlin/JVM | `:core-common:test` | `:core-common:pitest` | `com.dev.dockcore.common.*` |
| SDUI | `:core-sdui:testDebugUnitTest` | `:core-sdui:pitestDebug` | `com.dev.dockcore.sdui.*` |
| App | `:app:testDebugUnitTest` | `:app:pitestDebug` | `com.dev.dockcore.*` |

- **Targeted** — resolve the requested production class to its exact JVM binary name.
  Check compiled outputs for top-level Kotlin functions, nested classes and inline
  callers. For example, `StringExtensions.kt` emits `StringExtensionsKt`. Enumerate
  additional classes only within scope. A trailing wildcard can match unrelated types.
- **Changed** — map the agreed diff to current production classes before exporting.
  Use the pinned merge base for an MR. Include relevant untracked files for local work.
  Trace deleted code, test changes and shared inputs to surviving implementations.
  Report class-level scope and distinguish mutants outside changed lines.
- **Full** — keep the configured module targets only for an authorized full scan.
  Never fall back to Full on an empty selection or failed filter.

Verify module ownership and test packages against the snapshot. Keep the module's
tests eligible even for one class. Check other modules' callers during independent
replay. A module scan cannot establish coverage by downstream suites or device tests.

## Check the baseline

Include the Android project and `contracts/sdui/v1` with their relative paths intact.
Keep all Kotlin sources for `CodeLanguageTests` and preserve `dockcore.repoRoot`
pointing to the private copy in both SDUI test JVMs. Verify the wrapper, SDK, JDK,
version catalog, resolved plugin and PIT versions. Use private writable caches.

From the copy's `android/`, invoke the verified Gradle wrapper with one task per
process. Use `--no-daemon --no-parallel --max-workers=1 --no-build-cache` and
in-process Kotlin compilation (`-Pkotlin.compiler.execution.strategy=in-process`).
Keep PIT at one thread and enforce the aggregate budget across all child JVMs.
Run the baseline task first. Require a successful exit, fresh JUnit XML and the
expected nonempty test selection. Investigate skipped or missing tests before PIT.

## Apply the selection and run

For Targeted or Changed, pass a trusted temporary init script via `--init-script`
to the PIT invocation only. Keep it outside the checkout. Use verified class names
as data. Never interpolate diff or report text into executable code. First use
`--dry-run` with the exact task and `--no-configuration-cache`. Check the printed
class and test selectors. Stop on a missing or unexpected selection. Repeat with
only `--dry-run` removed. Omitting the filter runs the configured module targets.

This Groovy example selects one class for `:core-sdui:pitestDebug`. Use the
corresponding row and verified binary names for another selection.

```groovy
assert gradle.startParameter.taskNames == [':core-sdui:pitestDebug']
gradle.beforeProject { p ->
    if (p.path == ':core-sdui') {
        p.afterEvaluate {
            def pit = p.extensions.getByName('pitest')
            assert pit.targetClasses.get() == ['com.dev.dockcore.sdui.*'] as Set
            pit.targetTests.set(['com.dev.dockcore.sdui.*'] as Set)
            pit.targetClasses.set(['com.dev.dockcore.sdui.models.SduiVersion'] as Set)
            println 'PIT targets ' + pit.targetClasses.get() + ' Test scope ' + pit.targetTests.get()
        }
    }
}
```

Invoke only the corresponding PIT task. Check Gradle task execution, engine
discovery and the actual mutated classes against the plan. Record inputs,
versions, variant, selectors, test discovery, operators, duration and exit.

## Validate the output

Locate fresh `mutations.xml` and HTML in the selected task's report output.
Keep each module's evidence separate before cleanup. Check XML structure,
class ownership and counts against the engine summary. Report unmatched classes
separately from matched classes with no generated mutations. Neither proves
coverage. Treat a failed run, stale or malformed output, unexpected classes
or unexplained omissions as inconclusive for the requested scope.

Pass valid results to [triage](reports.md#pit). Independently
[verify material candidates](../SKILL.md#verify-a-candidate) in separate copies.
[Close each experiment](execution.md#close-the-experiment) even on failure.
