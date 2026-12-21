# Run Mutato for .NET

Use this guide for an authorized engine scan. For an existing report start with
[report triage](reports.md#mutato). Apply [execution safeguards](execution.md)
before setup and through cleanup. Use the same pinned inputs for every phase.

## Select production code and tests

Resolve projects from the solution and evaluated project references for the
requested configuration and target framework. Trace direct and transitive paths
from test projects to production code. Check the actual callers and assertions.
References alone do not prove coverage. Include all relevant suites. Use explicit
project paths and separate sequential scans for independent production projects.

| Scope | Selection |
|---|---|
| Targeted | For a specific regression, pass the fully qualified member or type to `--filter`. Check overloads. |
| Changed | For a diff, pass one or more `--files` selectors for affected production files or line ranges. |
| Full | For a complete project scan, omit both selectors. Keep the explicit project and test projects. |

For Changed, derive paths and inclusive **new-side** ranges from a zero-context
diff against the agreed base before exporting. Use the pinned merge base for an MR.
Include relevant local and untracked inputs for a local task. Match each selector
against the intended source inventory. Disambiguate repeated filenames. Do not
rely on Git history inside the copy. Pass selectors as data, never shell text.

For deletions, tests-only changes, contracts, DI or shared code, trace the affected
behavior to current implementations and callers. Widen to the enclosing member,
file or project within the approved scope and budget. Explain the expansion or
report a gap. Keep relevant tests enabled even when mutating just one line.

## Restore and check the baseline

From the private repository root use a trusted .NET SDK compatible with
[`global.json`](../../../../global.json). Verify the [tool manifest](../../../../.config/dotnet-tools.json)
and package sources against trusted inputs before restoring. Restore all listed
tools only when trusted. Never install a global fallback or run `mutato init`.

```text
dotnet tool restore --tool-manifest .config/dotnet-tools.json --disable-parallel
dotnet tool list --local
dotnet tool run mutato -- --version
dotnet test --solution DockCore.slnx -c Release
```

Verify the resolved command and version against the manifest, allowing build
metadata. On a missing tool, restore failure or mismatch, report the gap and
continue statically. Require a passing baseline and nonempty expected discovery.
Record the tests relevant to the selected suites separately from the solution total.

## Run and validate

For a Full scan like this SDK example, create a fresh private reports directory
first. Pass the wrapped lines as one argument list from the private repository
root. Substitute the verified project pair. Repeat `--test-project` for additional suites.

```text
dotnet tool run mutato -- --project sdk/DockCore.Sdk/DockCore.Sdk.csproj
  --test-project tests/DockCore.Tests/DockCore.Tests.csproj
  --configuration Release --workers 1 --guard-removal --recheck --no-history --plain
  --json ../reports/mutation.json --html ../reports/mutation.html
```

For Targeted append the first example argument pair. For Changed use the second
pair with the ranges computed from the actual diff.

```text
--filter DockCore.Sdk.Modules.Routing.ModuleRoute.QueryEquals
--files ModuleRoute.cs:100-102
```

Guard removal challenges rejection paths. Recheck repeats the unmutated baseline
to expose process state. Disabling history prevents reuse of past verdicts.
Allow for precompilation in the budget. A fresh cache can require a tool download.
One worker still requires aggregate limits. Report resource warnings separately.

Record revision, SDK, engine version, options, effective scope, duration and exit.
Compare engine discovery with the intended suites. Investigate discrepancies,
unexpected exclusions and unstable baselines. Verify fresh, complete output,
source mapping and actual mutant locations. Use the engine's working root to
map absolute paths before discarding the copy. Parse JSON and retain HTML for
inspection when present. A valid range with no mutants can exit successfully
before the engine baseline and emit only JSON. Report an empty scope separately
from an unmatched selector. Neither provides mutation evidence.
On failed execution or missing, stale or malformed JSON, report the limitation.
Never reuse an older file or infer that surviving mutants are absent.

Pass valid results to [triage](reports.md#mutato). Independently
[verify disputed verdicts](../SKILL.md#verify-a-candidate) in separate copies.
Keep engine counts intact. Apply no score gate. [Close each experiment](execution.md#close-the-experiment)
even on failure.
