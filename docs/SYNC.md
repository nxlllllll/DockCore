# DockCore Project Sync

> Shared state between **.NET / C#** and **Kotlin / Android**.
> Keep this file short: update facts in place and remove resolved handoff items.

## Status
- **Phase:** Phase 1 (Core MVP) — the agent initializes `core.diagnostics` at startup.
- **Done (`DEFAULT_DONE`):** `00.01`–`00.08`, `01.01`–`01.05`, `01.05a`, `01.09`–`01.10`
- **Next:**
  - **.NET:** Implement `01.06` (SignalR client and shared DTOs), then `01.07`–`01.08` (hub and HTTP SDUI endpoints).
  - **Android:** Next is `01.11` (Koin DI, Ktor Client + `AppResult`, Coil 3 deps, `MockEngine` tests), then `01.12` (Graphite Tonal Theme + `SduiRenderer` + `@Preview`).

## Project Parameters
### Android (`android/`)
- **Package / Namespace:** `com.dev.dockcore` (debug suffix `.debug` -> `com.dev.dockcore.debug`)
- **Modules:** `:app` (depends on `:core-sdui`), `:core-sdui` (`namespace = "com.dev.dockcore.sdui"`)
- **Stack (`gradle/libs.versions.toml`):** Kotlin `2.5.0`, AGP `9.5.3`, Compose BOM `2026.02.01`, `minSdk = 26`, `compileSdk/targetSdk = 37`, Koin `4.2.2`, Ktor Client `3.6.2` (OkHttp, ContentNegotiation, kotlinx.json, Logging, Mock), `kotlinx-serialization-json 1.13.0`, Navigation Compose `2.10.2`, `kotlinx-coroutines-test 1.11.0`. *(Next: add Coil 3 `coil-compose` + `coil-svg` + `coil-network-ktor3` for dynamic remote SVG icons.)*
- **Design System (Figma):** Graphite Tonal (`Dark` + `Light` 1:1) in Figma file `9VKjm5qP22RuvuXZIGCDHF` (`01 · Design System & SDUI Kit`, `02 · Screens (Final v1)`, Variable Collections `DockCore / Dark`, `DockCore / Light`, `DockCore / Foundations`).
- **Verification:** From `android/`, run the platform's Gradle wrapper (`gradlew` or `gradlew.bat`) with `:app:assembleDebug :app:testDebugUnitTest :core-sdui:testDebugUnitTest`.

### .NET / Backend / Agent
- **Module errors (`01.05a`):** Rebuild SDK consumers. Match `ModuleActionFailedResult.Error` by type. Declare stable codes with `[ErrorCode]`. Codes and required confirmation text cannot be blank. Public messages may be empty.
- **SDK JSON:** Use `DockCoreJsonConfigurator.CreateOptions()` for SDUI and module errors. SDUI type discovery lives in `SduiTypeRegistry`. Serialize plugin errors as `ModuleError` to keep local fields private. Unknown codes retain only `code` and `message`. SDUI v1 is unchanged.
- **Transport (`01.06`):** Use `RegisterNodeRequest` with `NodeInfo` and existing `ModuleManifest` items. Keep agent responses flat. For `type=error` and an unknown `code`, keep only `code` and `message`. For an unknown `type`, throw `UnknownResponseTypeException` with the received value. Reject malformed responses separately.
- **Diagnostics:** `core.diagnostics` is read-only. The screen shows agent and SDK versions separately (ADR-008). Agent uptime starts at module creation. System uptime excludes sleep. In `01.06`, reuse the lowercase hostname from `ModuleInitializer` for registration and validate the node ID before dispatch. In `01.07`–`01.08`, measure SignalR RTT per node on the Control Plane and show it on the node screen.
- **Solution:** `DockCore.slnx` (repo root)
- **Projects:** `sdk/DockCore.Sdk`, `shared/DockCore.Shared`, `backend/DockCore.ControlPlane.Api`, `agent/DockCore.Agent`, `tests/DockCore.Tests`
- **Build Infra:** `.NET SDK 11.0.100` (`global.json` + `Microsoft.Testing.Platform`), `Directory.Build.props` (`net11.0`, `runtime-async=on`, `TreatWarningsAsErrors`, `EnforceCodeStyleInBuild`, `AnalysisLevel=latest-recommended`, `UseArtifactsOutput` -> `artifacts/`, CI `NuGetAudit`), `Directory.Packages.props` (CPM + `BannedApiAnalyzers 5.6.0`, `Meziantou.Analyzer 3.0.350`, `ZLogger 2.6.2`, `TUnit 1.90.6`, `Microsoft.Extensions.TimeProvider.Testing 11.1.0`, `NetArchTest.Rules 1.3.2`, `Microsoft.CodeAnalysis.CSharp 5.12.0`), `BannedSymbols.txt`, Roslyn tests for English-only code tokens (`CodeLanguageTests`), named arguments and method arrow placement (`CodeStyleTests`), `Husky.Net 0.9.1` pre-commit (`dotnet format` on staged `.cs`).
- **Control Plane API URL (dev):** `http://localhost:5000` (Android emulator: `http://10.0.2.2:5000`, `GET /health` live)
- **Dev Infra (`deploy/compose.dev.yaml`, `.env.example`):** profiles `postgres` (`postgres:18-alpine`, `:5432`, db/user `dockcore`), `redis` (`redis:8-alpine`, `:6379` + `redis-insight` `:5540`), `rabbitmq` (`rabbitmq:4-management-alpine`, `:5672` / UI `:15672`), `all`.
- **SDUI Contract (`v1`):** `contracts/sdui/v1/` (`SPEC.md`, `nodes-screen.json`, `diagnostics-screen.json`, `module-screen.json`, `incident-screen.json`, `unknown-node-fallback.json`, `action-request.json`).
- **Remote Assets:** Yandex Object Storage (`SduiIcon { url, fallback, tintable }`).
- **Verify command:** `dotnet build DockCore.slnx && dotnet test --solution DockCore.slnx --no-build`

### Git / CI Workflow
- **Agent setup** — Read `.agents/skills/` in the current worktree. Discover capabilities at runtime. GitLab access can use an authenticated integration, CLI or API. Optional helpers run from the project root.
- **Task start** — `task-start` uses the conversation, worktree and handoffs to propose the next task. Wait for explicit approval of the approach before Git updates or implementation, even for small tasks.
- **Task finish** — `task-finish` runs full checks for affected platforms only. Agree on each correction separately from the commit message. Shared contract changes require both platforms.
- **Remote / Mirror:** GitLab `https://gitlab.com/nxlllllll/dockcore` (protected `master` + `dev`) -> Push Mirror to GitHub `nxlllllll/DockCore`.
- **Branches:** Protected `master` (receives merges only from `dev`, builds Release artifacts, Push Mirror -> GitHub); `dev` (integration branch); feature/fix branches (`feat/*`, `fixes/*`, `plugins/*`, etc.) branch off `dev` and merge into `dev` via MR.
- **CI** — `.gitlab-ci.yml` avoids duplicate pipelines and selects `dotnet-verify`, `android-verify` and `infra-verify` (`docker compose config`) by path. Changes in `contracts/**` require both app checks. `dev` and `master` run full verification. `master` also retains `release-dotnet` and `release-android` artifacts for 5 days.
- **CI troubleshooting** — `ci-fix` reports each root cause with evidence and verifies approved corrections locally. Leave retries to the user. After requested publication, observe automatic CI only.
- **MR submission** — `mr-submit` publishes committed changes and checks CI for the submitted SHA. Verify both project IDs before reusing an MR. Without conditional writes, show description updates in chat. Use `mr-review` for the gate.
- **MR fixes** — `mr-fix` explains each finding and waits for approval of each proposed fix before editing. Verify agreed fixes locally. Commit, publication and independent re-review need separate authorization.
- **Review chat** — Each review requires an explicit request. Run directly in a fresh session dedicated to the review. Otherwise delegate once without inherited context or give the user a prompt if unavailable.
- **Review delivery** — Follow `mr-review/references/handoff.md` for native results or optional file delivery, bounded waits and recovery. Verify the public review ID on summaries and CI updates. Only blockers get resolvable threads.
- **Finding decisions** — `mr-review` and `mr-fix` share `mr-review/references/findings.md`. Reassess current impact on every revision. Track verified Accepted and Deferred risks separately from fixes.
- **Git sync** — `git-sync` fast-forwards local `dev` and syncs topics from `origin/dev`. Preserve local edits and other worktrees. Retain recovery stashes by SHA. Every commit, including a merge commit, requires explicit message approval.
- **Git conflicts** — `git-resolve` handles local conflicts independently of GitLab. By default, edit and verify files, then report what still needs staging or continuation.
- **Review scope** — `mr-review` uses `skill-review` for agent-only changes (2–3 briefs). Mixed MRs also receive normal code review (2–3 briefs for small, low-risk changes, six for larger or sensitive changes). Run `skill-review` directly for a read-only local audit.
- **Review & Gate** — Verify publication and recheck both tips, diff base and pipeline. Revoke own approval on BLOCK. After published PASS and green CI, check `approvedBy` before `userPermissions.canApprove`. Approve the reviewed SHA and verify membership. Merge or schedule auto-merge only on explicit request.
- **Gate safeguards** — Unknown auto-merge state defers the gate and approval. Resolve verified fixes only while a separate mandatory manual check still blocks merge. Recheck before each resolution. Non-`master` MRs can skip the manual gate via `skip-review`, `[skip-review]` in the title or `SKIP_AI_REVIEW=true`.
- **Line endings:** `.gitattributes` enforces `LF` globally (`CRLF` for `.bat`/`.cmd`/`.ps1`).

## Handoff: Android -> .NET
- Android `01.09`–`01.10` done on `feat/android-sdui-core`: `:core-sdui` mirrors `DockCore.Sdk` (1 type per file under `enums/`, `models/`, `actions/`, `nodes/`, `serialization/`), uses automatic `@SerialName` sealed polymorphism + `polymorphicDefaultDeserializer` (`UnknownNode` / `UnknownAction` fallbacks, zero manual `when` dispatch tables), includes `SduiContractTests` (round-trip, `"type"`-first, coverage of all sealed subtypes via `kotlin-reflect`) and `CodeLanguageTests` using official `KotlinLexer` (`kotlin-compiler-embeddable`, `testImplementation` only).
- **Contract question (`SduiScreen.bottomActions`):** User noted `bottomActions` may hold non-button nodes in the future and likely should carry `"type"` (i.e. `IReadOnlyList<UiNode>?` instead of `IReadOnlyList<ButtonNode>?`). Currently Android matches the committed v1 golden fixtures (`List<ButtonNode>?` without `"type"`). The SDK owner should decide whether to migrate `BottomActions` to `UiNode[]` (and update `contracts/sdui/v1/*.json` + `SPEC.md`) now or during the Post-Phase-1 polish pass.
- Final Android namespace is `com.dev.dockcore` (not `dev.dockcore`).

## Handoff: .NET -> Android
- **Diagnostics:** Add `diagnostics-screen.json` to Kotlin round-trip tests and previews. Verify the Device, DockCore Agent and Runtime cards with no menus, actions or copyable rows.
- **Figma Design System:** Locked on **Graphite Tonal** (Dark + Light 1:1) in Figma file `9VKjm5qP22RuvuXZIGCDHF` (`01 · Design System & SDUI Kit`, `02 · Screens (Final v1)`). Exact HEX tokens and radii are mirrored in `contracts/sdui/v1/SPEC.md` and `docs/DECISIONS.md` (`ADR-007`). Needed for `01.12`.
- **Remote SVG Icons:** Add **Coil 3** (`coil-compose`, `coil-svg`, `coil-network-ktor3`) to `android/gradle/libs.versions.toml` and reuse the Ktor `HttpClient` to render `SduiIcon { url, fallback, tintable }` with local vector fallback when offline. Planned for `01.11`–`01.12`.
- **Dev Control Plane API URL:** `http://localhost:5000` (`http://10.0.2.2:5000` from emulator) with `GET /health` returning `{ status, contractVersion, timestampUtc }`.

## Deferred Agreements (Do Later)
- **Diagnostics:** Add module versions, origins and load status with PluginLoader (`02.06`). Show the actual execution mode with service hosting (`02.11`).
- **Module commands (`02.12`):** Keep `ExecuteAsync` on `IDockModule` until the command routing task. Move `ExecuteAsync` to `ICommandModule`, update dispatch and add `MapCommand` together.
- **Post-Phase-1 Polish / Hardening Stage (before Phase 2):** Insert a dedicated polish pass after Phase 1 MVP (`01.14`) to smooth out cross-stack rough edges:
  - Review existing .NET exceptions (`02.00`). Prefer a specific exception when it adds context or enables distinct handling. Preserve cancellation and standard argument guards.
  - Add a **Strict Contract Gate** (strict `ignoreUnknownKeys = false` + zero-`Unknown` assertion on v1 fixtures in Kotlin, plus full `[SduiNode]`/`[SduiAction]` fixture coverage check in C#).
  - Introduce **YAML-based single source of truth** (`contracts/sdui/.../*.yaml`) with code generation for both `.NET` (`DockCore.Sdk`) and `Kotlin` (`:core-sdui`) models, plus any other refinements collected during Phase 1.
