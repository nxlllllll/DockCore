# DockCore

Modular PC/server management and incident response platform with Server-Driven UI (SDUI).

## Tech Stack
- **Control Plane & Agent:** .NET 11 (Runtime Async), C# 15, ASP.NET Core Minimal API, SignalR (Client Results), SSE, PostgreSQL + DbUp, Redis, RabbitMQ
- **Android Client:** Kotlin 2, Jetpack Compose (Material 3), Koin, Ktor Client, `kotlinx.serialization`, Navigation Compose, CameraX, BiometricPrompt
- **CI/CD:** GitLab CI (MR checks + full Release build on `master`) + GitHub Push Mirror

## Monorepo Layout
- `contracts/` — shared golden SDUI JSON samples (C# and Kotlin contract tests)
- `sdk/` — `DockCore.Sdk` (`UiNode`, `[SduiNode]`, `IDockModule`, `ModuleAlert`)
- `backend/` — Control Plane services and `DockCore.Migrator` (DbUp)
- `agent/` — `DockCore.Agent` (PC/server host + plugin loader)
- `modules/` — external plugins (`System`, `Docker`)
- `tests/` — .NET tests (TUnit, NetArchTest, Testcontainers)
- `android/` — Kotlin + Jetpack Compose Android app
- `deploy/` — local dev Docker Compose and observability stack
- `docs/` — roadmap (`dockcore-roadmap.html`), cross-IDE sync (`SYNC.md`), and docs
