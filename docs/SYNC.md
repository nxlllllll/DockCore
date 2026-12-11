# DockCore Cross-IDE Sync

> Shared state between **Rider Agent (.NET / C#)** and **Android Studio Agent (Kotlin / Android)**.
> Keep this file short: update facts in place and remove resolved handoff items.

## Status
- **Phase:** Phase 0 Complete -> Phase 1 (Core MVP) next
- **Done (`DEFAULT_DONE`):** `00.01`–`00.08` (all of Phase 0)
- **Next:**
  - **Milestone:** Start Phase 1 — `01.01` (`contracts/sdui/v1/*.json` + `SPEC.md`).
  - **Rider (.NET):** Design & add `contracts/sdui/v1/` golden JSON files (`01.01`), then implement `DockCore.Sdk` SDUI models (`01.02`–`01.03`).
  - **Android:** Waiting for `01.01` (`contracts/sdui/v1/*.json`) to start Phase 1 (`01.09`–`01.14`).

## Project Parameters
### Android (`android/`)
- **Package / Namespace:** `com.dev.dockcore` (debug suffix `.debug` -> `com.dev.dockcore.debug`)
- **Modules:** `:app` (depends on `:core-sdui`), `:core-sdui` (`namespace = "com.dev.dockcore.sdui"`)
- **Stack (`gradle/libs.versions.toml`):** Kotlin `2.5.0`, AGP `9.5.3`, Compose BOM `2026.02.01`, `minSdk = 26`, `compileSdk/targetSdk = 37`, Koin `4.2.2`, Ktor Client `3.6.2` (OkHttp, ContentNegotiation, kotlinx.json, Logging, Mock), `kotlinx-serialization-json 1.13.0`, Navigation Compose `2.10.2`, `kotlinx-coroutines-test 1.11.0`.
- **Verify command:** `.\gradlew.bat :app:assembleDebug :app:testDebugUnitTest :core-sdui:testDebugUnitTest`

### .NET / Backend / Agent
- **Solution:** `DockCore.slnx` (repo root)
- **Projects:** `sdk/DockCore.Sdk`, `shared/DockCore.Shared`, `backend/DockCore.ControlPlane.Api`, `agent/DockCore.Agent`, `tests/DockCore.Tests`
- **Build Infra:** `.NET SDK 11.0.100` (`global.json` + `Microsoft.Testing.Platform`), `Directory.Build.props` (`net11.0`, `runtime-async=on`, `TreatWarningsAsErrors`, `EnforceCodeStyleInBuild`, `AnalysisLevel=latest-recommended`, `UseArtifactsOutput` -> `artifacts/`, CI `NuGetAudit`), `Directory.Packages.props` (CPM + `BannedApiAnalyzers 5.6.0`, `Meziantou.Analyzer 3.0.350`, `ZLogger 2.6.2`, `TUnit 1.90.6`, `NetArchTest.Rules 1.3.2`, `Microsoft.CodeAnalysis.CSharp 5.12.0`), `BannedSymbols.txt`, Roslyn English-only code test (`CodeLanguageTests`), `Husky.Net 0.9.1` pre-commit (`dotnet format` on staged `.cs`).
- **Control Plane API URL (dev):** `http://localhost:5000` (Android emulator: `http://10.0.2.2:5000`, `GET /health` live)
- **Dev Infra (`deploy/compose.dev.yaml`, `.env.example`):** profiles `postgres` (`postgres:18-alpine`, `:5432`, db/user `dockcore`), `redis` (`redis:8-alpine`, `:6379` + `redis-insight` `:5540`), `rabbitmq` (`rabbitmq:4-management-alpine`, `:5672` / UI `:15672`), `all`.
- **SDUI Contract:** `contracts/sdui/v1/` *(empty until `01.01`)*
- **Verify command:** `dotnet build DockCore.slnx && dotnet test --solution DockCore.slnx --no-build`

### Git / CI Workflow
- **Remote / Mirror:** GitLab `https://gitlab.com/nxlllllll/dockcore` (protected `master` + `dev`) -> Push Mirror to GitHub `nxlllllll/DockCore`.
- **Branches:** Protected `master` (receives merges only from `dev`, builds Release artifacts, Push Mirror -> GitHub); `dev` (integration branch); feature/fix branches (`feat/*`, `fixes/*`, `plugins/*`, etc.) branch off `dev` and merge into `dev` via MR.
- **CI (`.gitlab-ci.yml`):** `workflow:rules` (no duplicate MR/branch pipelines); MR triggers `dotnet-verify`, `android-verify`, and/or `infra-verify` (`docker compose config`) via `rules:changes` (both app checks run on `contracts/**`), followed by blocking manual `ai-review-gate` (`stage: review`, unlocked by `.agents/skills/mr-review/`; skippable on non-`master` MRs via `skip-review` label, `[skip-review]` title tag, or `SKIP_AI_REVIEW=true`); `dev` runs full verify; `master` runs full verify + `release-dotnet` & `release-android` artifacts (5-day retention).
- **Line endings:** `.gitattributes` enforces `LF` globally (`CRLF` for `.bat`/`.cmd`/`.ps1`).

## Handoff: Android -> Rider
- Android skeleton (`00.04`, `00.05`) is ready and builds/tests green.
- Final Android namespace is `com.dev.dockcore` (not `dev.dockcore`).
- Once `01.01` adds golden JSON files to `contracts/sdui/v1/`, Android Studio agent can implement `01.09`–`01.12` in parallel.

## Handoff: Rider -> Android
- Dev Control Plane API URL is fixed at `http://localhost:5000` (`http://10.0.2.2:5000` from emulator) with `GET /health` returning `{ status, contractVersion, timestampUtc }`.
- Phase 0 is complete (CI green with `.NET` + Android Release artifacts, GitHub mirror active, dev Compose ready, `ai-review-gate` + `.agents/skills/mr-review/` configured). Next step is `01.01` (`contracts/sdui/v1/`).
- **Code language policy:** `.NET` now enforces English-only code tokens via Roslyn (`tests/DockCore.Tests/CodeLanguageTests.cs` + `Infrastructure/CyrillicCodeScanner.cs`) while allowing Russian in comments and `/// <summary>`. Please add a matching unit test for Kotlin (`android/`) later (allow Cyrillic in `//`, `/* */`, and `/** */` KDoc; reject in code strings/identifiers).

## Deferred Agreements (Do Later)
- **Figma MCP + `contracts/sdui/v1/SPEC.md`:** User plans to design the UI in Figma and connect Figma MCP to Android Studio. Once the design and SDUI component list are finalized (start of Phase 1 / `01.01`), create a compact `contracts/sdui/v1/SPEC.md` table alongside the golden JSON files.
- **Kotlin `.editorconfig` rules:** Root `.editorconfig` intentionally covers general + C# rules only for now. Add Kotlin formatting rules later once the user settles on their preferred Kotlin code style.
