# DockCore Project Sync

> Shared state between **.NET / C#** and **Kotlin / Android**.
> Keep this file short: update facts in place and remove resolved handoff items.

## Status
- **Phase:** Phase 1 (Core MVP) — the agent initializes `core.diagnostics` at startup. Android networking verified locally on `feat/android-networking`.
- **Done (`DEFAULT_DONE`):** `00.01`–`00.08`, `01.01`–`01.05`, `01.05a`, `01.09`–`01.11`
- **Next:**
  - **.NET:** Implement `01.06` (SignalR client and shared DTOs), then `01.07`–`01.08` (hub and HTTP SDUI endpoints).
  - **Android:** After `feat/android-networking` merges into `dev`, remind the user to revisit the pending `android/AGENTS.md` change in the `chore/android-agent-rules` worktree for a separate commit. Then continue with `01.12` (Graphite Tonal theme and renderer) and `01.13` (navigation and screen state).

## Project Parameters
### Android (`android/`)
- **Package / Namespace:** `com.dev.dockcore` (debug suffix `.debug` -> `com.dev.dockcore.debug`)
- **Modules:** `:app` depends on `:core-sdui` (`namespace = "com.dev.dockcore.sdui"`). Both depend on `:core-common` (Kotlin/JVM, target 11).
- **Stack (`gradle/libs.versions.toml`):** Kotlin `2.5.0`, AGP `9.5.3`, Compose BOM `2026.02.01`, `minSdk = 26`, `compileSdk/targetSdk = 37`, Koin `4.2.2`, Ktor Client `3.6.2`, Coil `3.6.3` (Compose, SVG, Ktor 3), `kotlinx-serialization-json 1.13.0`, Navigation Compose `2.10.2`, `kotlinx-coroutines-test 1.11.0`.
- **API:** `SduiApi` uses `IApiClient` with `ApiType<T>` for typed GET/POST requests. Only `ControlPlaneApi` disables Ktor's default transformers so JSON decoding handles primitives, including strings. Keep future JWT on this client. Coil's `RemoteAssets` keeps default transformers. Verified with `MockEngine` pending backend `01.08`.
- **Android data:** `SduiRoutes` checks screen routes. `Failure` carries a sealed `AppError`. Request, connect and socket timeouts map to `TimeoutError`. Cancellation propagates to the caller.
- **JSON responses:** `ControlPlaneApi` rejects JSON bodies over 1 MiB with `InvalidResponseError` during decoding. This limit excludes request bodies, streamed files and `RemoteAssets`.
- **Error UI (`01.13`):** Use `error.localizedMessage` in Compose. A null or blank `AppError.message` falls back to the localized string resource with format arguments such as the HTTP status code.
- **API base URL:** `dockcore.debugUrl` defaults to `http://10.0.2.2:5000`. Use a LAN URL for devices. Set `dockcore.releaseUrl` to an HTTPS URL or leave it empty for `NotConfiguredError`. For both builds, Gradle requires a host in nonempty URLs, allows path prefixes and rejects queries and fragments. Only Debug allows HTTP.
- **Contract tests:** `:app` and `:core-sdui` load `contracts/sdui/v1` as JVM test resources. Only the Kotlin source scan needs `dockcore.repoRoot`.
- **Android 17+:** Debug declares `ACCESS_LOCAL_NETWORK`. Request it before LAN access in `01.13`. For local testing use `adb shell pm grant com.dev.dockcore.debug android.permission.ACCESS_LOCAL_NETWORK`.
- **Design System (Figma):** Graphite Tonal (`Dark` + `Light` 1:1) in Figma file `9VKjm5qP22RuvuXZIGCDHF` (`01 · Design System & SDUI Kit`, `02 · Screens (Final v1)`, Variable Collections `DockCore / Dark`, `DockCore / Light`, `DockCore / Foundations`).
- **Verification:** From `android/`, run the platform's Gradle wrapper (`gradlew` or `gradlew.bat`) with `:core-common:test :core-sdui:testDebugUnitTest :app:testDebugUnitTest :app:assembleDebug`.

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
- **Task processing** — [task-process](../.agents/skills/task-process/SKILL.md) implements, verifies and explains each agreed step. Resume from [local task state](../.agents/skills/shared/task-state.md#resume). Pause for discussion and a commit decision between steps unless the user requests a batch.
- **Task finish** — Verify each independent change with its tests and docs. Get user approval for each commit scope and message separately from corrections. Follow [local verification](../.agents/skills/shared/verification.md) for full affected-platform coverage, sequential heavy checks and evidence reuse. Shared contracts require both platforms.
- **Mutation testing** — Detached same-project MRs compare the live target and source sequentially. By default, SDK and test C# changes select Mutato, Android main and unit test Kotlin/Java changes select [PIT classes](../.agents/skills/mutation-test/references/pit.md#gitlab-ci), and SDUI JSON selects both. For full scans, set [`mutation-scope`](../.agents/skills/shared/gitlab.md#mutation-jobs) in a new MR pipeline. CI retains results for 7 days. No score gate.
- **Remote / Mirror:** [Resolve DockCore by GitLab project ID](../.agents/skills/shared/gitlab.md#identify-dockcore) for protected `master` and `dev`. GitHub `nxlllllll/DockCore` is a push mirror.
- **Branches:** Follow the [semi-linear merge policy](../.agents/skills/shared/gitlab.md#merge-policy) with automatic rebase off. Squash topic MRs into `dev`. Promote only `dev` into `master` without squash. Check that `dev` includes the release commit afterwards. Protect both branches.
- **CI** — `.gitlab-ci.yml` avoids duplicate pipelines and selects `dotnet-verify`, `android-verify` and `infra-verify` by path. [Infrastructure checks](../tools/verify-infra.sh) cover both Compose configurations, skill scripts and mutation helpers without live scans. Changes in `contracts/**` require both app checks. `dev` and `master` run full verification. `master` also retains `release-dotnet` and `release-android` artifacts for 5 days.
- **CI troubleshooting** — `ci-fix` reports each root cause with evidence and verifies approved corrections locally. Leave retries to the user. After requested publication, observe automatic CI only.
- **Publication** — Follow [mr-submit modes](../.agents/skills/mr-submit/SKILL.md#select-the-mode). Push only verifies the remote SHA. Description only [guards edits with lock_version](../.agents/skills/mr-submit/SKILL.md#update-existing-text) and stops without CI. Only Submit may create a missing MR pipeline when authorized.
- **GitLab text** — [Check Quick Actions](../.agents/skills/shared/gitlab.md#quick-action-check) in descriptions and comments. [Check CI skip directives](../.agents/skills/shared/gitlab.md#ci-skip-checks) in full commit messages and MR titles. MR updates preserve only the text inside [Manual Notes markers](../.agents/skills/mr-submit/SKILL.md#manual-notes).
- **MR fixes** — `mr-fix` explains each finding and waits for approval of each proposed fix before editing. Verify agreed fixes locally. Commit, publication and independent re-review need separate authorization.
- **Review chat** — Each review requires an explicit request. Run directly in a fresh session dedicated to the review. Otherwise delegate once without inherited context or give the user a prompt if unavailable.
- **Review delivery** — Follow `mr-review/references/handoff.md` for delivery and recovery. [Check new recommendations](../.agents/skills/mr-review/SKILL.md#select-new-recommendations) for reachability, consequence and value before assigning IDs. Preserve prior IDs. Verify a separate resolvable thread per blocker and pending recommendation before one plain summary. Verify the public review ID on summaries and CI updates.
- **Recommendation decisions** — After delivery, a definitive decline for a specific minor LOW recommendation authorizes one reasoned reply and closure under [mr-fix safeguards](../.agents/skills/mr-fix/SKILL.md#handle-recommendation-decisions). Explain objections first and wait. Verify published fixes in independent re-review.
- **Finding decisions** — `mr-review` and `mr-fix` share [finding rules](../.agents/skills/shared/findings.md). Reassess current impact on every revision. Track verified Accepted and Deferred risks separately from fixes.
- **Git sync** — [Sync dev](../.agents/skills/git-sync/SKILL.md#task-boundaries) at approved start or resume, between independent steps, before final checks and on request. Recheck freshness before READY. Show the [merge message](../.agents/skills/git-sync/SKILL.md#dev-merge-message). Restore task edits by stash SHA. Pause on unrelated edits or disputed resolutions. No push.
- **Git conflicts** — `git-resolve` handles local conflicts independently of GitLab. By default, edit and verify files, then report what still needs staging or continuation.
- **Review scope** — `mr-review` uses `skill-review` for agent-only changes (2–3 briefs). Standard and mixed MRs use 2–3 code briefs for small, low-risk changes. Full reviews cover seven, with a dedicated Architecture reviewer in the first wave. Run `skill-review` directly for a read-only local audit.
- **Review chat** — Use the same short section per blocker or recommendation in direct and relayed reports. Include a source link, problem and impact. Keep detailed evidence in GitLab.
- **Review & Gate** — Pin both tips and diff base. [Follow the latest MR pipeline](../.agents/skills/shared/gitlab.md#follow-the-latest-mr-pipeline) on the same revision. Revoke own approval on BLOCK. After verified PASS and green CI, check `approvedBy` before `userPermissions.canApprove`. Approve the reviewed SHA and verify membership. Merge only on explicit request. Never schedule auto-merge.
- **MR merge** — [mr-merge](../.agents/skills/mr-merge/SKILL.md) checks readiness read-only. An explicit immediate merge requires the latest verified PASS on unchanged tips and base, current approvals, resolved discussions and green CI. It may renew a verified replacement gate without starting a review.
- **Gate safeguards** — Unknown auto-merge state defers the gate and approval. Resolve verified fixes only while a separate mandatory manual check still blocks merge. Recheck before each resolution.
- **Review exception** — For a single MR pipeline into `dev`, the user can choose Pipelines → Run pipeline with modified values → `skip-ai-review=true`. [Agents keep the default](../.agents/skills/shared/gitlab.md#manual-review-gate) (`false`). Verification still runs. Other targets always require the manual gate.
- **Line endings:** `.gitattributes` enforces `LF` globally (`CRLF` for `.bat`/`.cmd`/`.ps1`).

## Handoff: Android -> .NET
- **Mutato (MR !17)** — CI allows the pinned tool to run on .NET 11. After syncing !17 with the fix in `dev`, verify that `mutation-sdk` starts Mutato and produces reports for both revisions.
- **Command idempotency (`01.08`, MR !12 F1):** The Control Plane API owns duplicate prevention for `POST /api/sdui/actions`. Keep Android retries enabled. OkHttp can replay a POST after a lost response or a 503 with `Retry-After: 0`. Before enabling side effects, agree with Android on a stable ID per user operation, reused across retries. The API must atomically register the operation and return its status or stored result on replay without dispatching it twice.
- **Contract question (`SduiScreen.bottomActions`):** User noted `bottomActions` may hold non-button nodes in the future and likely should carry `"type"` (i.e. `IReadOnlyList<UiNode>?` instead of `IReadOnlyList<ButtonNode>?`). Currently Android matches the committed v1 golden fixtures (`List<ButtonNode>?` without `"type"`). The SDK owner should decide whether to migrate `BottomActions` to `UiNode[]` (and update `contracts/sdui/v1/*.json` + `SPEC.md`) now or during the Post-Phase-1 polish pass.
- Final Android namespace is `com.dev.dockcore` (not `dev.dockcore`).

## Handoff: .NET -> Android
- **Diagnostics:** Add `diagnostics-screen.json` to Kotlin round-trip tests and previews. Verify the Device, DockCore Agent and Runtime cards with no menus, actions or copyable rows.
- **Figma Design System:** Locked on **Graphite Tonal** (Dark + Light 1:1) in Figma file `9VKjm5qP22RuvuXZIGCDHF` (`01 · Design System & SDUI Kit`, `02 · Screens (Final v1)`). Exact HEX tokens and radii are mirrored in `contracts/sdui/v1/SPEC.md` and `docs/DECISIONS.md` (`ADR-007`). Needed for `01.12`.
- **Remote SVG Icons:** Coil is configured in `:app`. Render `SduiIcon { url, fallback, tintable }` with a local vector fallback in `01.12`.
- **Dev Control Plane API URL:** `http://localhost:5000` (`http://10.0.2.2:5000` from emulator) with `GET /health` returning `{ status, contractVersion, timestampUtc }`.

## Deferred Agreements (Do Later)
- **Mutation reports** — The agent builds a [local HTML report](../.agents/skills/mutation-test/references/html-report.md) from target and source Mutato and PIT results. Keep scope gaps and independent probes separate.
- **Diagnostics:** Add module versions, origins and load status with PluginLoader (`02.06`). Show the actual execution mode with service hosting (`02.11`).
- **Module commands (`02.12`):** Keep `ExecuteAsync` on `IDockModule` until the command routing task. Move `ExecuteAsync` to `ICommandModule`, update dispatch and add `MapCommand` together.
- **Android `02.14`:** Switch API servers in Debug without rebuilding or restarting. Consider a debug menu for emulator, USB and LAN testing. Apply the same Debug URL rules before saving on the device. Keep Release unchanged.
- **Post-Phase-1 Polish / Hardening Stage (before Phase 2):** Insert a dedicated polish pass after Phase 1 MVP (`01.14`) to smooth out cross-stack rough edges:
  - Review existing .NET exceptions (`02.00`). Prefer a specific exception when it adds context or enables distinct handling. Preserve cancellation and standard argument guards.
  - Add a **Strict Contract Gate** (strict `ignoreUnknownKeys = false` + zero-`Unknown` assertion on v1 fixtures in Kotlin, plus full `[SduiNode]`/`[SduiAction]` fixture coverage check in C#).
  - Introduce **YAML-based single source of truth** (`contracts/sdui/.../*.yaml`) with code generation for both `.NET` (`DockCore.Sdk`) and `Kotlin` (`:core-sdui`) models, plus any other refinements collected during Phase 1.
