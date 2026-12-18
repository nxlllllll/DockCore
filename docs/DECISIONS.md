# DockCore Architecture Decisions (Mini-ADR)

> Short record of settled choices and why we made them.
> Do not revisit or reverse these decisions without explicit user confirmation.

## ADR-001: Monorepo with .NET 11 (Runtime Async) + Kotlin 2 / Compose
- **Decision:** Keep backend, agent, SDK, plugins, shared SDUI contracts, and Android app in one monorepo (`dockcore/`). Enable `<Features>runtime-async=on</Features>` on `.NET 11`.
- **Why:** Shared golden JSON contracts (`contracts/sdui/v1/`) stay version-locked across C# and Kotlin CI checks without cross-repo drift.

## ADR-002: SDUI Polymorphism & Forward Compatibility
- **Decision:** In C# (`DockCore.Sdk`), annotate each concrete `UiNode` with `[SduiNode("...")]` and auto-register all subtypes from `typeof(UiNode).Assembly` via `DefaultJsonTypeInfoResolver.Modifiers` (fail-fast on duplicates/missing attributes). In Kotlin (`:core-sdui`), model `UiNode` as a `@Serializable sealed interface` with `@SerialName` and a custom fallback returning `UiNode.Unknown`.
- **Why:** Eliminates giant `[JsonDerivedType]` lists on the base type in C# and guarantees older Android APKs never crash when the server introduces new widgets.

## ADR-003: Dual Transport (SignalR + SSE)
- **Decision:** Use SignalR (with Client Results) between `DockCore.Agent` and Control Plane, and HTTP + Server-Sent Events (SSE) between Control Plane and Android.
- **Why:** Agents sit behind NAT and need bidirectional RPC from server to PC; Android only needs request/response + lightweight server-to-client live updates.

## ADR-004: Android DI (Koin) & Networking (Ktor + OkHttp)
- **Decision:** Start with Koin for DI and Ktor Client (OkHttp engine + `kotlinx.serialization` + SSE) for networking. Keep constructor injection clean so migrating to Hilt later remains low-friction.
- **Why:** Koin mirrors .NET's `IServiceCollection` without KSP annotation-processing boilerplate; Ktor natively supports coroutines, SSE, and `MockEngine` unit tests.

## ADR-005: Android Module Split & Package Naming
- **Decision:** Keep package/namespace `com.dev.dockcore` with `applicationIdSuffix = ".debug"` for debug builds, and separate `:core-sdui` (`com.dev.dockcore.sdui`) from `:app`. Both depend directly on `:core-common` for Kotlin/JVM utilities that can run and be tested without Android or SDUI dependencies.
- **Why:** Allows Debug and Release APKs side-by-side on one phone and keeps the SDUI parser/renderer cleanly isolated for JVM contract and Roborazzi screenshot tests.

## ADR-006: PostgreSQL + DbUp (Plain SQL Migrations)
- **Decision:** Use PostgreSQL with explicit versioned SQL migrations managed by DbUp (`DockCore.Migrator`).
- **Why:** Predictable, reviewable SQL schemas without ORM migration magic.

## ADR-007: Visual Design System (Graphite Tonal), Remote SVG Icons & SDUI v1 Anatomy
- **Decision:** Adopt the **Graphite Tonal** visual system (Dark-first `#0D1016` / `#141922` with 1:1 Light parity `#F1F4F9` / `#FFFFFF`, whisper `1px` borders, `Inter` + `JetBrains Mono`, M3 active nav pill, documented in Figma file `9VKjm5qP22RuvuXZIGCDHF` and `contracts/sdui/v1/SPEC.md`).
- **SDUI v1 Core Nodes (10):** `column`, `row`, `card` (tap-navigable with optional circular avatar + status dot + `⋮` overflow `menu` + module `chips`), `text`, `badge`, `button`, `divider`, `key_value` (with optional `copyable`), `metric_bar`, and `list_row`. Planned Phase 2–3 extensions: `sparkline_group`, `line_chart`, `log_block`, `section`.
- **Actions & Confirmations:** `SduiAction` supports `navigate`, `invoke` (with `risk: safe | confirm | biometric` and rich `SduiConfirmation` supporting `summary` rows and optional `requireInput`), `copy`, `refresh`, and `open_url`.
- **Dynamic Remote Icons:** Host plugin/node SVG icons on **Yandex Object Storage**. Render and cache them via **Coil 3** (`coil-compose`, `coil-svg`, `coil-network-ktor3`) with a local vector fallback from `SduiIcon { url, fallback, tintable }`.
- **HTTP isolation:** Koin owns two singleton Ktor/OkHttp clients with type qualifiers. Use `ControlPlaneApi` for SDUI JSON and future API authentication. Coil uses `RemoteAssets` so external icon requests never inherit Control Plane credentials. Share only timeout settings, redirect policy and `Retry-After` overflow protection for HTTP 408 and 503.
- **Why:** External plugins can ship custom icons without rebuilding the Android APK, cards stay clean and thumb-friendly (tap to open, `⋮` for secondary actions), and risky operations have explicit, configurable safety gates.

## ADR-008: Plugin Contract (`IDockModule`) & Isolated Per-Plugin DI Loader
- **Decision:** Keep `DockCore.Sdk` free of external NuGet dependencies and define `IDockModule : IAsyncDisposable` without default interface implementations (`Manifest`, `ValueTask InitializeAsync(ModuleHostInfo, CancellationToken)`, `Task<SduiScreen> RenderAsync(ModuleRenderContext, CancellationToken)`, `Task<ModuleActionResult> ExecuteAsync(ModuleActionContext, CancellationToken)`). Group host OS details into `OperatingSystemInfo` (`Platform`, `Name`, `Version`, `CpuArchitecture`, `IsElevated`), model routing as a closed `ModuleRoute` hierarchy (`MainModuleRoute` / `SubModuleRoute`, no `null`), keep action `Payload` as standard `JsonObject?`, propagate distributed tracing natively via `System.Diagnostics.Activity.Current`, and target platforms via `[Flags] enum ModulePlatforms`.
- **Action results:** Keep `ModuleActionResult` closed with two sealed outcomes, `ModuleActionSuccessResult` and `ModuleActionFailedResult`. Plugins can return custom `ModuleError` records via `ModuleActionResult.Failure`. Declare each new code once with `[ErrorCode]`. Derived records inherit the code unless they declare their own. The SDK resolves built-in errors by code. Unknown codes retain only `code` and the public `message`. Keep local diagnostics, entered confirmation text and exceptions out of JSON. The SDK has no transport dependency.
- **Versions:** Use four-part `System.Version` values. Read the SDK and current SDUI contract versions from `DockCore.Sdk` and the agent version from `DockCore.Agent`. Report both SDK and agent versions separately. Each module declares its own version in `ModuleManifest.Version`. Built-in CoreDiagnostics ships with the agent and uses its assembly version.
- **External Plugin Loading (Phase 2, `02.06`):** Built-in modules register directly in `DockCore.Agent` DI; external DLL plugins loaded via collectible `AssemblyLoadContext` will expose an `IDockModuleInstaller` (`ConfigureServices(IServiceCollection)`) resolved inside an isolated child `ServiceProvider` per plugin rather than using `ActivatorUtilities.CreateInstance` directly on module types.
- **Why:** Keeps `DockCore.Sdk` minimal and strongly typed with zero `null`-route or string-version ambiguity, leverages native `.NET` `Activity` tracing without context bloat, avoids reflection-based activation hacks for external plugins, and ensures clean resource disposal on plugin hot-unload.

