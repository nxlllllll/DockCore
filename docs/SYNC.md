# DockCore Cross-IDE Sync

> Shared state between **Rider Agent (.NET / C#)** and **Android Studio Agent (Kotlin / Android)**.
> Keep this file short: update facts in place and remove resolved handoff items.

## Status
- **Phase:** Phase 1 (Core MVP) — plugin contract merged into `dev` (!4).
- **Done (`DEFAULT_DONE`):** `00.01`–`00.08`, `01.01`–`01.04`
- **Next:**
  - **Rider (.NET):** Implement `01.05` (`CoreDiagnosticsModule` in `DockCore.Agent` on a separate branch), then `01.06`–`01.08` (SignalR + HTTP SDUI endpoints).
  - **Android:** Implementing `01.09`–`01.12` in parallel against `contracts/sdui/v1/` and Figma file `9VKjm5qP22RuvuXZIGCDHF`.

## Project Parameters
### Android (`android/`)
- **Package / Namespace:** `com.dev.dockcore` (debug suffix `.debug` -> `com.dev.dockcore.debug`)
- **Modules:** `:app` (depends on `:core-sdui`), `:core-sdui` (`namespace = "com.dev.dockcore.sdui"`)
- **Stack (`gradle/libs.versions.toml`):** Kotlin `2.5.0`, AGP `9.5.3`, Compose BOM `2026.02.01`, `minSdk = 26`, `compileSdk/targetSdk = 37`, Koin `4.2.2`, Ktor Client `3.6.2` (OkHttp, ContentNegotiation, kotlinx.json, Logging, Mock), `kotlinx-serialization-json 1.13.0`, Navigation Compose `2.10.2`, `kotlinx-coroutines-test 1.11.0`. *(Next: add Coil 3 `coil-compose` + `coil-svg` + `coil-network-ktor3` for dynamic remote SVG icons.)*
- **Design System (Figma):** Graphite Tonal (`Dark` + `Light` 1:1) in Figma file `9VKjm5qP22RuvuXZIGCDHF` (`01 · Design System & SDUI Kit`, `02 · Screens (Final v1)`, Variable Collections `DockCore / Dark`, `DockCore / Light`, `DockCore / Foundations`).
- **Verify command:** `.\gradlew.bat :app:assembleDebug :app:testDebugUnitTest :core-sdui:testDebugUnitTest`

### .NET / Backend / Agent
- **Solution:** `DockCore.slnx` (repo root)
- **Projects:** `sdk/DockCore.Sdk`, `shared/DockCore.Shared`, `backend/DockCore.ControlPlane.Api`, `agent/DockCore.Agent`, `tests/DockCore.Tests`
- **Build Infra:** `.NET SDK 11.0.100` (`global.json` + `Microsoft.Testing.Platform`), `Directory.Build.props` (`net11.0`, `runtime-async=on`, `TreatWarningsAsErrors`, `EnforceCodeStyleInBuild`, `AnalysisLevel=latest-recommended`, `UseArtifactsOutput` -> `artifacts/`, CI `NuGetAudit`), `Directory.Packages.props` (CPM + `BannedApiAnalyzers 5.6.0`, `Meziantou.Analyzer 3.0.350`, `ZLogger 2.6.2`, `TUnit 1.90.6`, `NetArchTest.Rules 1.3.2`, `Microsoft.CodeAnalysis.CSharp 5.12.0`), `BannedSymbols.txt`, Roslyn English-only code test (`CodeLanguageTests`), `Husky.Net 0.9.1` pre-commit (`dotnet format` on staged `.cs`).
- **Control Plane API URL (dev):** `http://localhost:5000` (Android emulator: `http://10.0.2.2:5000`, `GET /health` live)
- **Dev Infra (`deploy/compose.dev.yaml`, `.env.example`):** profiles `postgres` (`postgres:18-alpine`, `:5432`, db/user `dockcore`), `redis` (`redis:8-alpine`, `:6379` + `redis-insight` `:5540`), `rabbitmq` (`rabbitmq:4-management-alpine`, `:5672` / UI `:15672`), `all`.
- **SDUI Contract (`v1`):** `contracts/sdui/v1/` (`SPEC.md`, `nodes-screen.json`, `module-screen.json`, `incident-screen.json`, `unknown-node-fallback.json`, `action-request.json`).
- **Remote Assets:** Yandex Object Storage (`SduiIcon { url, fallback, tintable }`).
- **Verify command:** `dotnet build DockCore.slnx && dotnet test --solution DockCore.slnx --no-build`

### Git / CI Workflow
- **Agent setup** — Codex and Antigravity share `.agents/skills/` in each worktree. Run Node.js helpers from the repository root. Rider Air forwards GitLab MCP to agent sessions. Standalone Antigravity can use `.agents/mcp_config.json` with local OAuth.
- **Task start** — `task-start` uses the conversation, worktree and handoffs to propose the next task. Wait for explicit approval of the approach before Git updates or implementation, even for small tasks.
- **Task finish** — `task-finish` runs full checks for affected platforms only. Agree on each correction separately from the commit message. Shared contract changes require both platforms.
- **Remote / Mirror:** GitLab `https://gitlab.com/nxlllllll/dockcore` (protected `master` + `dev`) -> Push Mirror to GitHub `nxlllllll/DockCore`.
- **Branches:** Protected `master` (receives merges only from `dev`, builds Release artifacts, Push Mirror -> GitHub); `dev` (integration branch); feature/fix branches (`feat/*`, `fixes/*`, `plugins/*`, etc.) branch off `dev` and merge into `dev` via MR.
- **CI** — `.gitlab-ci.yml` avoids duplicate pipelines and selects `dotnet-verify`, `android-verify` and `infra-verify` (`docker compose config`) by path. Changes in `contracts/**` require both app checks. `dev` and `master` run full verification. `master` also retains `release-dotnet` and `release-android` artifacts for 5 days.
- **CI troubleshooting** — `ci-fix` reports each root cause with evidence and verifies approved corrections locally. Leave retries to the user. After requested publication, observe automatic CI only.
- **MR submission** — `mr-submit` publishes committed changes and checks CI for the submitted SHA. Verify both project IDs before reusing an MR. Without conditional writes, show description updates in chat. Use `mr-review` for the gate.
- **MR fixes** — `mr-fix` verifies feedback and tests fixes locally. Publication and independent MR re-review require separate intent. Never replace a closed or merged MR implicitly.
- **Review chat** — Each MR review or re-review requires an explicit user request. Only then start a fresh chat and relay the result, or give the user a prompt if orchestration is unavailable.
- **Git sync** — `git-sync` fast-forwards local `dev` and syncs topics from `origin/dev`. Preserve local edits and other worktrees. Retain recovery stashes by SHA. Every commit, including a merge commit, requires explicit message approval.
- **Git conflicts** — `git-resolve` handles local conflicts independently of GitLab. By default, edit and verify files, then report what still needs staging or continuation.
- **Review scope** — `mr-review` uses `skill-review` for agent-only changes (2–3 briefs). Mixed MRs also receive normal code review (2–3 briefs for small, low-risk changes, six for larger or sensitive changes). Run `skill-review` directly for a read-only local audit.
- **Review & Gate** — Verify the verdict and all findings in the MR. Recheck both branch tips, diff base and pipeline before relaying results. Revoke own approval on BLOCK. Only a published PASS permits the gate and approval after successful CI. Merge or schedule auto-merge only on explicit user request.
- **Gate safeguards** — Unknown auto-merge state defers the gate and approval. Resolve verified fixes only while a separate mandatory manual check still blocks merge. Recheck before each resolution. Non-`master` MRs can skip the manual gate via `skip-review`, `[skip-review]` in the title or `SKIP_AI_REVIEW=true`.
- **Line endings:** `.gitattributes` enforces `LF` globally (`CRLF` for `.bat`/`.cmd`/`.ps1`).

## Handoff: Android -> Rider
- Android skeleton (`00.04`, `00.05`) is ready and builds/tests green.
- Final Android namespace is `com.dev.dockcore` (not `dev.dockcore`).

## Handoff: Rider -> Android
- **SDUI Contract v1 update (action needed in `:core-sdui`):**
  - `SduiScreen.contractVersion` and `SduiActionRequest.contractVersion` changed from `int` (`1`) to a 4-part `Version` type (serialized in JSON as `"1.0.0.0"`, `System.Version` in C#, model as a dedicated `Version` type in Kotlin; `GET /health` also returns `"contractVersion": "1.0.0.0"`).
  - All 5 fixtures in `contracts/sdui/v1/` and `contracts/sdui/v1/SPEC.md` are updated accordingly (`payload` format unchanged).
- **`01.01` SDUI Contract v1 is ready:** Read `contracts/sdui/v1/SPEC.md` and the 5 golden JSON fixtures (`nodes-screen.json`, `module-screen.json`, `incident-screen.json`, `unknown-node-fallback.json`, `action-request.json`). You can now implement `01.09`–`01.12` in parallel (note: 10 v1 nodes — `column`, `row`, `card`, `text`, `badge`, `button`, `divider`, `key_value`, `metric_bar`, `list_row` + `UiNode.Unknown` fallback; `SduiAction` has `navigate`, `invoke` with rich `SduiConfirmation`, `copy`, `refresh`, and `open_url`; `SduiScreen.bottomActions` items are concrete `ButtonNode` objects without `"type"` so no custom list serializer is needed on either platform).
- **Figma Design System:** Locked on **Graphite Tonal** (Dark + Light 1:1) in Figma file `9VKjm5qP22RuvuXZIGCDHF` (`01 · Design System & SDUI Kit`, `02 · Screens (Final v1)`). Exact HEX tokens and radii are mirrored in `contracts/sdui/v1/SPEC.md` and `docs/DECISIONS.md` (`ADR-007`).
- **Remote SVG Icons:** Add **Coil 3** (`coil-compose`, `coil-svg`, `coil-network-ktor3`) to `android/gradle/libs.versions.toml` and reuse the Ktor `HttpClient` to render `SduiIcon { url, fallback, tintable }` with local vector fallback when offline.
- **Dev Control Plane API URL:** `http://localhost:5000` (`http://10.0.2.2:5000` from emulator) with `GET /health` returning `{ status, contractVersion, timestampUtc }`.
- **Code language policy:** `.NET` enforces English-only code tokens via Roslyn (`tests/DockCore.Tests/CodeLanguageTests.cs`). Please add a matching Kotlin unit test later (allow Cyrillic in comments/KDoc; reject in code strings/identifiers).

## Deferred Agreements (Do Later)
- **Kotlin `.editorconfig` rules:** Root `.editorconfig` intentionally covers general + C# rules only for now. Add Kotlin formatting rules later once the user settles on their preferred Kotlin code style.
