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
- **Decision:** Keep package/namespace `com.dev.dockcore` with `applicationIdSuffix = ".debug"` for debug builds, and separate `:core-sdui` (`com.dev.dockcore.sdui`) from `:app`.
- **Why:** Allows Debug and Release APKs side-by-side on one phone and keeps the SDUI parser/renderer cleanly isolated for JVM contract and Roborazzi screenshot tests.

## ADR-006: PostgreSQL + DbUp (Plain SQL Migrations)
- **Decision:** Use PostgreSQL with explicit versioned SQL migrations managed by DbUp (`DockCore.Migrator`).
- **Why:** Predictable, reviewable SQL schemas without ORM migration magic.
