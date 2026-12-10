# DockCore Android Agent Rules

> Supplements root `../AGENTS.md` with Android/Kotlin-specific rules.

## Project Structure & Packages
- **Modules:**
  - `:app` (`com.dev.dockcore`, debug `applicationIdSuffix = ".debug"`) — DI wiring, networking, ViewModels, Navigation, Material 3 theme, Android system integrations (CameraX, BiometricPrompt, Notifications).
  - `:core-sdui` (`com.dev.dockcore.sdui`) — pure SDUI models (`UiNode`, `SduiScreen`, `SduiAction`), polymorphic JSON parser with `UiNode.Unknown` fallback, and reusable Compose `SduiRenderer`. Keep `:core-sdui` decoupled from `:app` networking/DI.
- **Dependencies:** Always manage library/plugin versions via `gradle/libs.versions.toml` (never hardcode versions in module `build.gradle.kts`). Run Gradle Sync after dependency edits.

## Compose, State & Architecture
- **UDF / State:** Use `ViewModel` + immutable `StateFlow<UiState>` (collected via `collectAsStateWithLifecycle()`). Never call network/repository logic directly inside `@Composable` functions.
- **DI (Koin):** Register dependencies in clean Koin modules (`single`, `factory`, `viewModelOf`) and keep constructor injection plain so a future migration to Hilt stays straightforward.
- **Networking (Ktor):** Wrap HTTP/SSE responses in a typed result wrapper (`AppResult`); use Ktor `MockEngine` for unit tests.
- **Serialization:** Use `kotlinx.serialization` with explicit `@SerialName` matching `contracts/sdui/v1/*.json`. Unknown node types must deserialize to `UiNode.Unknown` instead of throwing.
- **Previews:** Add lightweight `@Preview` functions for SDUI components and screens using golden sample data.

## Design & Style Notes
- **UI Design (Figma MCP):** Before styling final screens/components in Phase 1+, check whether a Figma design is attached via MCP and follow its tokens/spacing/typography.
- **Kotlin Code Style:** Do not enforce opinionated custom Kotlin formatting rules in `.editorconfig` yet — the user is still forming their preferred Kotlin style. Keep code idiomatic and clean.

## Verification
- After changes in `android/`, run:
  `.\gradlew.bat :app:assembleDebug :app:testDebugUnitTest :core-sdui:testDebugUnitTest`
