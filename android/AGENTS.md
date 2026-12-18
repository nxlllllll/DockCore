# DockCore Android Agent Rules

> Supplements root `../AGENTS.md` with Android/Kotlin-specific rules.

## Project Structure & Packages
- **Modules:**
  - `:app` (`com.dev.dockcore`, debug `applicationIdSuffix = ".debug"`) — DI wiring, networking, ViewModels, Navigation, Material 3 theme, Android system integrations (CameraX, BiometricPrompt, Notifications).
  - `:core-sdui` (`com.dev.dockcore.sdui`) — pure SDUI models (`UiNode`, `SduiScreen`, `SduiAction`), polymorphic JSON parser with `UnknownNode`/`UnknownAction` fallback, and reusable Compose `SduiRenderer`. Keep `:core-sdui` decoupled from `:app` networking/DI.
  - `:core-common` (`com.dev.dockcore.common`) — Kotlin/JVM utilities shared by `:app` and `:core-sdui`. Keep Android APIs, application models, DI and networking out of this module.
- **Dependencies:** Always manage library/plugin versions via `gradle/libs.versions.toml` (never hardcode versions in module `build.gradle.kts`). Run Gradle Sync after dependency edits.

## Compose, State & Architecture
- **UDF / State:** Use `ViewModel` + immutable `StateFlow<UiState>` (collected via `collectAsStateWithLifecycle()`). Never call network/repository logic directly inside `@Composable` functions.
- **DI (Koin):** Register dependencies in clean Koin modules (`single`, `factory`, `viewModelOf`) and keep constructor injection plain so a future migration to Hilt stays straightforward.
- **Networking (Ktor):** Wrap HTTP/SSE responses in a typed result wrapper (`AppResult`); use Ktor `MockEngine` for unit tests.
- **Serialization:** Use `kotlinx.serialization` with explicit `@SerialName` on concrete sealed subtypes (automatic registration — avoid manual `when` dispatch tables for known nodes/actions). Unknown node/action types must deserialize to `UnknownNode` / `UnknownAction` instead of throwing.
- **Previews:** Add lightweight `@Preview` functions for SDUI components and screens using golden sample data.

## Kotlin Style Preferences
- One type per `.kt` file (including enums, sealed subtypes, test fixtures, and test infrastructure), mirroring the C# SDK layout (`enums/`, `models/`, `actions/`, `nodes/`, `serialization/`).
- Prefer explicit type annotations on local variables and properties (`val screen: SduiScreen = ...`).
- Prefer named arguments on function and constructor calls (`decodeFromString(deserializer = ..., string = ...)`).
- Max line length `120` (configured in root `.editorconfig`).
- Avoid deprecated positional `(a, b)` destructuring in Kotlin 2.5+; use explicit property access (e.g., `entry.key`, `entry.value`) or Kotlin 2.5 `[a, b]` syntax when destructuring by position.
- English-only code tokens and string literals (enforced by `CodeLanguageTests`; Cyrillic is allowed in comments/KDoc).

## Design Notes
- **UI Design (Figma MCP):** Before styling final screens/components in Phase 1+, check whether a Figma design is attached via MCP and follow its tokens/spacing/typography (`9VKjm5qP22RuvuXZIGCDHF` — Graphite Tonal).

## Verification
- After changes in `android/`, run:
  `.\gradlew.bat :core-common:test :core-sdui:testDebugUnitTest :app:testDebugUnitTest :app:assembleDebug`
