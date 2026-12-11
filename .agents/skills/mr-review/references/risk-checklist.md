# DockCore MR Risk & Production Quality Audit Checklist

Use this checklist during the 4-agent consensus review for **DockCore** (`nxlllllll/dockcore`). Every finding must cite actual diff/code evidence and a concrete failure scenario.

## 1. Security, Auth & Trust Boundaries (CRITICAL / HIGH)
- **Secrets & credentials:** Hardcoded API keys, JWT signing keys, pairing secrets, DB/Redis/RabbitMQ passwords, private keys, certificates, or committed `.env` / `*.secret.json` / `.jks` / `.keystore` files.
- **Control Plane & Agent trust boundary:** Missing authn/authz or device/user ownership checks (IDOR) on API endpoints, SSE streams, SignalR hubs, or Agent RPC/action dispatch. Never allow one user/device to trigger actions on another user's Agent without explicit authorization.
- **Command / process / plugin execution safety:** Shell/process argument injection, unvalidated plugin inputs, path traversal (`../`), or executing arbitrary commands received from SDUI action payloads without strict allowlisting/validation.
- **Privilege escalation & mass assignment:** Binding raw request DTOs directly into persisted entities exposing internal fields (`Role`, `OwnerId`, `AgentId`, `Permissions`).
- **Injection & cryptography:** Raw string interpolation in SQL (DbUp/Npgsql/Dapper), regex/NoSQL injection, non-CSPRNG tokens/pairing codes (`new Random()`), non-constant-time secret comparison, disabled TLS certificate validation, or overly permissive CORS (`*` with credentials).
- **Unsafe deserialization & sensitive exposure:** Unrestricted polymorphic deserialization outside the allowed `UiNode` assembly; leaking tokens, pairing codes, cookies, stack traces, or PII into ZLogger logs, metrics, or client error payloads.

## 2. Correctness, Edge Cases & Reliability (CRITICAL / HIGH)
- **Nullability & bounds:** Null dereferences, unguarded nullable unwrapping (`!` / `!!`), out-of-range indexing, off-by-one errors, integer overflow/precision bugs.
- **Input boundaries & time/locale:** Missing validation at API/SignalR/SSE/SDUI boundaries (negative/zero limits, `NaN`/`Infinity`, oversized strings/payloads, invalid timestamps/timezones), culture-dependent parsing/formatting.
- **Error handling & silent failures:** Swallowed exceptions (`catch {}`), overly broad catches masking fatal errors, rethrowing with lost stack trace (`throw ex;`), or background workers/SignalR handlers/SSE producers silently dying or dropping events without logging/recovery.
- **Resource & lifecycle leaks:** Undisposed streams, DB connections, HTTP responses, `CancellationTokenRegistration`, timers, SignalR hub connections, or SSE channels; broken graceful shutdown dropping in-flight commands.

## 3. Concurrency, Transport (SignalR + SSE) & Consistency (CRITICAL / HIGH)
- **Race conditions & deadlocks:** Unsynchronized shared mutable state (e.g., connected agent registries, active sessions), non-atomic check-then-act / read-modify-write, lock-ordering inversions, blocking on async calls.
- **SignalR (Agent <-> Control Plane, ADR-003):** Missing timeouts or `CancellationToken` on Client Results RPC calls, leaked state when an Agent disconnects abruptly or reconnects with a new `ConnectionId`, duplicate registration races, unbounded message sizes.
- **SSE (Control Plane -> Android, ADR-003):** Unbounded per-client event queues (memory leak on slow/dead mobile clients), missing client-disconnect cancellation (`HttpContext.RequestAborted`), broken reconnect/backoff loops, or missing heartbeat/timeout handling.
- **Idempotency, retries & partial failures:** Non-idempotent action endpoints/handlers duplicating side effects on retry; DB write + Redis/RabbitMQ/SignalR side effect leaving inconsistent state on failure; retry storms without backoff/jitter.
- **Caching hazards:** Unbounded in-memory caches, missing TTL/eviction, cache stampede, or caching user/agent-specific data under a shared key (cross-user leak).

## 4. SDUI Contracts (`contracts/sdui/v1/`) & Database Migrations (CRITICAL / HIGH)
- **SDUI contract & forward compatibility (ADR-002):**
  - Breaking changes to `contracts/sdui/v1/*.json` (removed/renamed fields, changed discriminators or types) without versioning or backward compatibility.
  - Drift between `contracts/sdui/v1/*.json`, C# `[SduiNode("...")]` models in `DockCore.Sdk`, and Kotlin `@SerialName` models in `:core-sdui`.
  - Breaking `UiNode.Unknown` fallback on Android (older APKs MUST NOT crash on unknown server node types) or breaking fail-fast duplicate/missing `[SduiNode]` checks in C#.
- **PostgreSQL + DbUp migrations (ADR-006):**
  - Destructive or table-locking DDL (`DROP COLUMN/TABLE`, `NOT NULL` without default/backfill, renaming columns still read by currently deployed Control Plane instances, `CREATE INDEX` without `CONCURRENTLY` on hot tables).
  - Unparameterized SQL, non-versioned/edited already-applied migration scripts, or unbatched/unfiltered `UPDATE`/`DELETE`.
- **Rolling-deploy compatibility:** New Control Plane unable to read existing DB rows/cached payloads, or new payloads crashing currently deployed Agents/APKs.

## 5. Performance, Scalability & DoS Risks (HIGH / MEDIUM)
- **Unbounded work & OOM:** Loading full tables/files/streams into memory (`SELECT *` without pagination/limits, unbounded upload/JSON/SDUI tree nesting depth), unbounded in-memory buffers.
- **Database & I/O hotspots:** N+1 queries in loops, missing PostgreSQL indexes for new `WHERE`/`JOIN`/`ORDER BY` paths, missing timeouts on outbound HTTP/RPC/DB calls.
- **CPU / ReDoS traps:** Catastrophic backtracking regexes on untrusted input, accidental `O(n^2)` scans on hot paths or large SDUI trees.

## 6. DockCore Architecture, ADRs & Build Rules (HIGH)
- **ADR-001–ADR-006 compliance (`docs/DECISIONS.md`):** Do not silently reverse settled choices (Runtime Async `.NET 11`, `[SduiNode]` auto-registration + Kotlin `UiNode.Unknown`, SignalR + SSE, Koin + Ktor, `:core-sdui`/`:app` split, PostgreSQL + DbUp).
- **Module boundaries:**
  - `android/core-sdui` (`com.dev.dockcore.sdui`) MUST stay decoupled from `:app` networking, DI, and Android platform integrations.
  - `DockCore.Sdk` MUST stay lightweight and free of Control Plane / DB / ASP.NET host dependencies (verify `NetArchTest` rules).
- **Package & dependency management:**
  - `.NET`: all NuGet versions in `Directory.Packages.props` (CPM) — no hardcoded `Version="..."` in `.csproj`.
  - `Android`: all library/plugin versions in `android/gradle/libs.versions.toml` — no hardcoded versions in `build.gradle.kts`.
  - Flag suspicious, unmaintained, or unintended breaking dependency additions.
- **Config, sync & ownership:** Unsafe fallbacks when env vars are missing (e.g., dev password/debug mode active in prod), startup crash on missing optional config, high-cardinality metric labels, unintended cross-stack edits violating `AGENTS.md` dual-agent boundaries, or changed ports/endpoints/contracts not reflected in `docs/SYNC.md`.

## 7. Testing, Regression Protection & Test Quality (HIGH)
- **Real regression coverage:**
  - Every bug fix MUST include a regression test that would fail before the fix and passes after it.
  - Non-trivial production logic, SDUI models/parsers, SignalR/SSE handlers, endpoints, and security/validation checks MUST have tests covering both happy paths and concrete edge/failure modes (`TUnit` / `NetArchTest` on `.NET`; JUnit / `MockEngine` / `:core-sdui` contract tests on Android).
- **Reject "tests for the sake of tests" (hollow / theater tests):**
  - **Tautological or mock-only tests:** Tests that only assert what a mock was just configured to return, verify internal call sequences instead of observable behavior, or mock out the unit under test so the test stays green even if production logic is broken.
  - **Shallow assertions:** Checking only `!= null`, `IsNotEmpty`, or "does not throw" when exact state transitions, output fields, contract JSON shape, or error types/codes are what actually protect against regressions.
  - **Mirrored implementation:** Copying the production formula/branching verbatim into the test so a bug in the logic passes identically in both places.
  - **Mutation sanity check:** Ask *"If a condition were inverted, a boundary shifted by 1, or a key side effect removed in the changed code, would these tests actually fail?"* If not, flag the missing/weak assertion.
- **Weakened or flaky tests:** Deleted/loosened existing assertions, skipped tests (`[Skip]`/`@Ignore`), or tests coupled to wall-clock time, live network, random ordering, or local paths.

## 8. Method Summaries, Code-Doc Accuracy & Code Language (HIGH / MEDIUM)
- **English-only code tokens (HIGH):** All code identifiers, string/char literals, log templates, error messages, and `contracts/sdui/v1/*.json` payloads MUST be in English (no Cyrillic in code). Comments (`//`, `/* */`, `/** */`) and doc summaries (`/// <summary>`, KDoc) ARE allowed in Russian or English. (C# is also enforced by `CodeLanguageTests` in CI; reviewers must still guard Kotlin `android/` and JSON contracts.)
- **Simple summary on new methods:** Newly added non-trivial `public`/`internal` production methods/functions (and complex `private` helpers) MUST have a short, plain 1–2 sentence summary (C# `/// <summary>` / Kotlin `/** ... */`, in Russian or English) explaining what the method does. (Exemptions: trivial property getters/setters, simple constructors/records/data classes, trivial single-purpose private helpers, `@Preview`, overrides inheriting docs, and self-descriptive test methods.)
- **Summary MUST truthfully match the code:** Compare every new or edited method summary against the actual implementation. Flag as **HIGH** any summary that is misleading, stale after a refactor, copy-pasted from another method, or omits critical behavior (e.g., claims read-only while mutating state, claims "returns null" when it throws, or misstates units/defaults/side effects).
- **Keep it concise:** Prefer a simple, accurate summary over boilerplate `<param>`/`<returns>` essays that add noise without clarifying behavior.

## 9. Stack-Specific Deep Checks (Apply Only to Languages Present in the Diff)

### .NET 11 / C# (`sdk/`, `shared/`, `backend/`, `agent/`, `modules/`, `tests/`)
- **Banned APIs (`BannedSymbols.txt`):** `DateTime.Now`/`UtcNow`/`Today` & `DateTimeOffset.Now`/`UtcNow` (use `TimeProvider`), `Guid.NewGuid()` (use `Guid.CreateVersion7()`), sync-over-async (`.Result`, `.Wait()`, `.GetAwaiter().GetResult()`), `Thread.Sleep`, `new HttpClient()` (use `IHttpClientFactory`), `new Random()` (use `Random.Shared` / `RandomNumberGenerator`), `Newtonsoft.Json`.
- **Logging (`ZLogger`):** Use `ZLogger` structured logging (`ZLogInformation`, `ZLogWarning`, `ZLogError`, `ZLogDebug`) instead of legacy `ILogger.LogInformation` string interpolation or allocations on hot paths.
- `async void` (crashes the process on unhandled exceptions).
- Captive DI dependencies (`Scoped` injected into `Singleton` or `BackgroundService` without `IServiceScope`).
- Missing `CancellationToken` propagation across async I/O, SignalR, DB, and HTTP calls.
- `System.Text.Json` polymorphic registration (`DefaultJsonTypeInfoResolver.Modifiers`) broken, non-fail-fast, or bypassing `[SduiNode]` convention.
- Unjustified `#pragma warning disable` / `[SuppressMessage]` bypassing `TreatWarningsAsErrors`, `Meziantou.Analyzer`, or `BannedApiAnalyzers`.

### Kotlin 2 / Android / Jetpack Compose (`android/`)
- Swallowing `CancellationException` inside `catch (e: Exception)` or `runCatching` (breaks structured concurrency — must rethrow).
- Blocking I/O or heavy CPU work on `Dispatchers.Main`; `GlobalScope` or leaked `CoroutineScope`.
- Compose / UDF violations (`android/AGENTS.md`): network/repository calls or side effects directly inside `@Composable` body instead of `ViewModel`/`LaunchedEffect`; mutable state exposed outside `ViewModel`; collecting `StateFlow` without lifecycle awareness (`collectAsStateWithLifecycle()`); missing stable `key` in `LazyColumn`/`LazyRow`.
- Memory leaks: retaining `Activity`/`View`/`Context` in `ViewModel`, Koin `single`, or long-lived callbacks.
- Koin DI: avoid service-locator anti-pattern (`get()` scattered in business logic) so clean constructor injection stays Hilt-ready (ADR-004).
- Ktor networking: wrap HTTP/SSE results in typed `AppResult`, properly close/cancel SSE sessions on lifecycle stop.
- Release & Android security: R8/ProGuard stripping `kotlinx.serialization` / Ktor classes, cleartext HTTP allowed in release builds (debug-only for `10.0.2.2`), exported components in `AndroidManifest.xml` without permission protection, unsafe `WebView` settings.

### Docker / Compose / GitLab CI (`deploy/`, `.gitlab-ci.yml`, `.env.example`)
- Secrets baked into `Dockerfile` layers, `ARG`s, `deploy/compose.dev.yaml`, or CI logs; unpinned floating tags where stability matters.
- Overprivileged containers (`privileged: true`, host network/PID mounts, unnecessary root).
- `.gitlab-ci.yml`: broken `workflow:rules` causing duplicate pipelines, `rules:changes` missing impacted paths (especially `contracts/**/*` triggering BOTH `dotnet-verify` and `android-verify`), script injection via unquoted MR titles/branch names, or bypassing `ai-review-gate` / protected branch rules.

---

## Anti-Noise Rules (What NOT to Block On)

Reviewers MUST NOT mark a DockCore MR as blocked for:
1. **Kotlin formatting / code style preferences** — root `.editorconfig` intentionally defers Kotlin formatting rules (`android/AGENTS.md`, `docs/SYNC.md`).
2. **C# formatting / import order / subjective naming** already enforced by `dotnet format`, `.editorconfig`, and analyzers in CI.
3. **Speculative "what if" scaling concerns** without concrete evidence that the changed path handles unbounded or large data.
4. **Pre-existing untouched code** outside the MR diff, unless the MR actively triggers or worsens a defect in it.
5. **Inline line-by-line comments or verbose doc essays** inside self-explanatory method bodies (enforce concise, accurate method summaries per Section 8, not bloated boilerplate).
6. **Micro-optimizations or alternative refactorings** when the current code is clear, safe, and idiomatic.
7. **Uncorroborated hunches** — if you cannot verify a concrete failure in the diff/codebase, omit it.
