# DockCore review cases

Use the cases that intersect changed behavior and its consumers. For each risky flow compare
a normal call with a boundary or failure case. Check existing guards and tests before reporting.
Apply the impact and evidence rules in [SKILL.md](../SKILL.md). Treat planned features in
`docs/SYNC.md` as context unless the current MR implements them. Check current
exposure separately from future harm using [finding decisions](../../shared/findings.md).
Planned protection cannot mitigate a currently reachable failure.

## Architecture

1. Trace the most consequential choices across the whole diff, including choices omitted
   from the description. Identify who owns state, dependencies, contracts and failure recovery.
   Read the actual callers before comparing the design with **Architecture Decisions** and
   applicable ADRs. Flag unknown intent internally instead of inventing a rationale.
2. Try to disprove each key assumption with a supported caller, failure or upgrade path.
   For example, if the API owns deduplication, follow a lost reply through retry, operation
   identity and dispatch. Check whether a side effect can already run twice.
3. Compare the chosen design with keeping the baseline or another feasible option under
   the same constraints. Weigh coupling, compatibility, testability and migration cost.
   For a new abstraction, identify the concrete change it simplifies or makes harder.
4. Return the decision, evidence and remaining uncertainty to the lead. For a finding,
   explain which premise was wrong, which constraint changed or where implementation
   diverged. Show the consequence and a viable remedy with its trade-off. Apply the
   [finding rules](../../shared/findings.md) even for recorded decisions. A preferred
   design or missing rationale alone does not establish a defect.

## Behavior and failure handling

- Trace the entry point, validation, state transitions, persistent writes, response and UI.
  Compare base and head for defaults, missing vs empty values, duplicates, unknown IDs, zero,
  limits ±1, overflow, non-finite numbers, malformed input, locale, units and UTC boundaries.
- Work through failure **after** each external effect. Can a timeout report failure after a
  successful command? Can a retry repeat it? Include cancellation after commit, a lost reply,
  partial initialization, concurrent requests and shutdown with work in flight.
- Check timeouts, exception mapping, swallowed failures, lost stack traces, background worker
  survival and disposal on all exits. Verify the caller can distinguish cancellation, validation,
  unavailable services and successful results. Check that logs identify the failure safely.

## Trust boundaries and sensitive data

- Trace the authenticated user through pairing, HTTP, SignalR, SSE, routing and module dispatch.
  Check ownership per node and resource, revocation on reconnect, pairing code expiry and reuse,
  cache partitioning and server-controlled identity, role and permission fields.
- Verify authorization and required confirmation before side effects. Trace `incident-screen.json`
  through `action-request.json` into `ModuleActionContext`. Match target, module, command, payload
  and `confirmedInput` to the current operation. Check cancellation, stale dialogs, double taps
  and replay. A client risk label or biometric prompt alone cannot enforce server policy.
- Check allowed commands, typed inputs, path confinement, process argument boundaries, SQL
  parameters, permitted deserialization types, TLS validation, CORS and token randomness.
- Follow credentials, pairing data, cookies, PII and exceptions into logs, metrics, client
  errors, CI traces, caches, artifacts, committed files and container layers. Distinguish real
  secrets from examples. Report locations only. Check dev credentials cannot become prod defaults.

## SDUI wire format and rendering (ADR-002, ADR-007)

Read `contracts/sdui/v1/SPEC.md` and the actual fixtures. Inspect both serializers, endpoint
options and consumers. Compare old reader/new writer and new reader/old writer where supported.
A round trip through two simultaneously changed endpoints can hide a compatibility break.

- Check `contractVersion` as a four-part string across SDK assembly metadata, health, screens
  and requests. Check camelCase fields and enum strings, null omission, omitted defaults,
  unknown fields, optional object payloads, and `metric_bar.percent` at 0 and 100.
- In `nodes-screen.json`, `module-screen.json` and `incident-screen.json`, check `type` first
  on polymorphic nodes and actions. Concrete `bottomActions` buttons, badge objects and menu
  items omit it. Their nested polymorphic actions still need it. Compare the same button inside
  `root` and at the bottom of a screen.
- Verify `[SduiNode]` and `[SduiAction]` registration, missing or duplicate discriminators,
  sealed subtypes, resolver ordering and repeated configuration. Check Kotlin `@SerialName` parity.
  For `unknown-node-fallback.json` the C# contract test expects `JsonException`. Android should
  preserve known siblings and map future nodes to `UiNode.Unknown(rawType)`. Do not assume the
  same fallback for unknown actions.
- Check card taps vs menu actions, refresh without duplicate navigation, HTTPS-only `open_url`,
  dark/light tone and status parity, long text and accessible action labels. Exercise missing,
  offline or invalid SVGs, fallback icons, tinting and redirects. A shared Ktor client must
  keep API credentials off external asset requests.

## SDK, plugins and .NET (ADR-001, ADR-008)

- Compare public API signatures, cancellation tokens, nullable defaults, enum values and callers.
  Inspect `ArchitectureTests` and actual project references. Keep `DockCore.Sdk` independent of
  host, shared, DB and external runtime packages. Distinguish build-only analyzers.
- Trace `IDockModule` registration and lifecycle where implemented. Check duplicate manifest IDs,
  `MinSdkVersion`, platform flags including `None`, canceled or failed initialization, in-flight
  render/execute during shutdown and one-time async disposal. For external loading check isolated
  DI scopes, unload references and event subscriptions.
- Verify main vs sub-route parsing, empty segments, rejected paths and query preservation.
  Check that external plugins cannot extend closed route or result hierarchies. Check typed success,
  unknown command, invalid payload, confirmation and execution failure results at the caller.
  Keep internal exceptions off the wire. Trace `Activity.Current` across asynchronous calls.
- Inspect `BannedSymbols.txt`, `Directory.Build.props`, `Directory.Packages.props`, analyzer
  suppressions and pinned SDK. Check explicit async/await, lost cancellation, repeated ValueTask
  consumption, blocking waits, async void, captive scoped services, `TimeProvider` and ZLogger.
  Match exact symbols and overloads before flagging a banned API.

## Concurrency, transport and storage (ADR-003, ADR-006)

- Write out a concrete interleaving for shared state. Try a late disconnect from connection A
  after B reconnects, a late SignalR Client Result after timeout and two commands for one key.
  Check atomic updates, lock order, result correlation, cleanup and duplicate delivery.
- Test SSE slow readers, disconnect via `RequestAborted`, reconnect gaps, duplicate events,
  subscription cleanup and backoff. Check bounded queues, stale caches and retry amplification.
- Compare a fresh PostgreSQL install with an upgrade from deployed data. Inspect DbUp ordering,
  edited applied scripts, backfills, nullability, uniqueness, lock duration, transaction boundaries
  and old binaries during rollback. Check consistency between DB writes and messages or cache updates.
- For performance claims, show how input size multiplies work. Check pagination, N+1 queries,
  repeated scans, query plans where available, cache eviction, stream buffering, nested SDUI,
  regex costs, external timeouts and metric cardinality. Give a bound or a real input path.

## Android (ADR-004, ADR-005)

- Keep `:core-sdui` independent of `:app` networking and DI. Check constructor injection, Koin
  scopes, retained Activity references, immutable ViewModel state, lifecycle-aware collection
  and typed Ktor results. Check for repository calls directly in composable bodies.
- Trace rotation, returning from background and switching nodes during a request. Look for stale
  responses, duplicate effects on recomposition, unstable item identities, main-thread I/O,
  leaked scopes or sessions and swallowed `CancellationException` in catches or `runCatching`.
- Check `android/AGENTS.md`, `android/gradle/libs.versions.toml`, exported components, deep links,
  WebView settings, release network policy, R8 and serialization. A debug build cannot prove
  release behavior. Keep the emulator cleartext exception limited to development.

## CI, build and deployment

- Compare required jobs with the [GitLab checks](../../shared/gitlab.md). Trace MR, dev and release rules,
  deleted and renamed paths, duplicate pipelines, manual gate semantics and artifact paths.
  Check whether tests, lint or release steps can silently stop running or tolerate failure.
- Check that NuGet versions stay in `Directory.Packages.props` and Android library and plugin
  versions in `android/gradle/libs.versions.toml`. Verify dependency sources and runtime compatibility.
- Check untrusted CI variables, cache isolation, job permissions and scripts behind manual jobs.
- Check Docker build context, layers, mounted paths, privileges, host access, floating tags,
  Compose profiles, exposed ports, environment defaults, startup and shutdown order.

## Tests and documentation

- Locate the exact test method, input and assertion that protect each risky change. Check
  discovery, filters, resources and actual CI commands. Verify the Kotlin test reads golden
  JSON before crediting contract coverage. Inspect TUnit, NetArchTest, JUnit or MockEngine
  assertions as applicable.
- For fixes, identify a test that fails on base and passes on head or describe the missing
  regression check. Use [mutation checks](#mutation-checks) to challenge the assertion.
- Check loosened assertions, skipped suites, mocked production logic, mirrored formulas, fixtures
  rewritten to match a bug, wall-clock sleeps and order-dependent tests. Prefer assertions
  on observable results, state and side effects. A missing test alone does not prove a defect.
- Check Russian XML summaries for public C# APIs and enum values per `AGENTS.md`. Compare
  documented side effects, units and errors with the code. Check English code tokens in C#
  and Kotlin and English golden JSON payloads. `CodeLanguageTests` checks only C# for Cyrillic.
  Check changed ports, routes, packages and contract handoffs against `docs/SYNC.md`.
  Keep ordinary documentation gaps advisory. Skip formatting debates, deferred Kotlin style,
  speculative refactors and unrelated historical gaps.

## Mutation checks

1. Start with the contract or observable effect the change implements or tests. Choose a
   plausible implementation mistake and an input that distinguishes it from the pinned head. Keep tests,
   fixtures and expected results fixed. Skip equivalent changes and speculation.
2. Predict the wrong result. Trace the input to the exact test and assertion that would fail,
   or explain why the suite would miss it. Check discovery, platform and CI selection.
   For example, omit a required field during encoding. Decoding the request can restore a
   default and hide the omission. Comparing the wire JSON to an independent fixture catches it.
3. Label a static trace as predicted. Only the lead may run a bounded probe when safe and
   already permitted. Use a disposable isolated copy of the pinned head, trusted tooling
   and no credentials, external effects or untrusted build steps. Never change a checkout,
   push a mutant or start CI for this check. Otherwise stay with static evidence.
4. For a run, record the revision, input, edit, test selection and results. Require a green
   baseline, then change only the implementation and rerun the same tests. Confirm the
   changed path ran. Count a detection only for the expected failure that clears on
   restoration. A survivor needs a passing run that reaches the change. Record missing
   coverage separately and limit conclusions to the tests and platform checked.
   A failed build, flaky baseline, timeout or unrelated failure is inconclusive.
5. Before reporting a gap, check other tests and guards. Name the consequence and the
   missing assertion. A hypothetical defect, survivor count or score alone never blocks
   a merge. Apply the [evidence rules](../SKILL.md#decide-from-evidence) to the actual head.
