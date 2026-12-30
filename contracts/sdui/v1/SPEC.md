# DockCore SDUI Contract v1 Specification

> Canonical cross-platform contract between `.NET 11` (`sdk/DockCore.Sdk`) and `Kotlin / Compose` (`android/core-sdui`).
> Golden fixtures in this directory are verified by both C# (TUnit) and Kotlin (Gradle) contract tests in CI.

Use a non-empty GUID in hyphenated D format for every `nodeId` and node route segment.
Emit lowercase hex digits (for example `019b4cf0-2a55-7000-8000-0123456789ab`).
The host name is display data. Module IDs remain case-sensitive strings.

## 1. Visual Design System Reference
- **Style:** Graphite Tonal (Dark-first with 1:1 Light theme parity).
- **Figma Reference:** File `9VKjm5qP22RuvuXZIGCDHF` — pages `01 · Design System & SDUI Kit` and `02 · Screens (Final v1)`.
- **Figma Variable Collections:** `DockCore / Dark` (21 color tokens), `DockCore / Light` (21 color tokens), `DockCore / Foundations` (radii & 8pt spacing).
- **Typography:** `Inter` (UI labels, headings, body) + `JetBrains Mono` (IPs, metrics, file paths, container images, logs).
- **Core Color Tokens (Dark / Light):**
  - `bg/canvas`: `#0D1016` / `#F1F4F9`
  - `bg/surface`: `#141922` / `#FFFFFF`
  - `bg/surface-2`: `#1C2330` / `#E9EEF5`
  - `border/default`: `#202836` / `#E1E7F0`
  - `text/primary`: `#F1F4F9` / `#0F172A`
  - `text/secondary`: `#9AA6B8` / `#4F5E74`
  - `accent/primary`: `#3B8DF8` / `#2563EB`
  - `status/ok`: `#22C55E` / `#16A34A`
  - `status/warn`: `#F59E0B` / `#D97706`
  - `status/error`: `#EF4444` / `#DC2626`
- **Radii:** Input `10dp`, Button `12dp`, Card `14dp`, Dialog `20dp`, Chip/Badge/Nav pill `99dp`.

## 2. Serialization Rules
- Encoding: UTF-8 JSON, `camelCase` property names.
- Polymorphism: `"type"` discriminator property **must appear first** on every polymorphic `UiNode` and `SduiAction` object. Concrete typed slots (`SduiScreen.bottomActions`, `badge`, `menu`) omit `"type"`.
- Forward compatibility: Clients must ignore unknown JSON properties and deserialize unrecognized `UiNode.type` values into `UiNode.Unknown(rawType)` without crashing.
- Null omission: Optional properties may be omitted when `null` or empty.

## 3. Envelope & Shared Value Objects

| Type | Fields | Notes |
|---|---|---|
| `SduiScreen` | `contractVersion: Version` (JSON `"1.0.0.0"`), `screenId: string`, `title: string`, `subtitle?: string`, `badge?: SduiBadge`, `menu?: SduiMenuItem[]`, `root: UiNode`, `bottomActions?: ButtonNode[]` | Top-level response from `GET /api/sdui/...` and `POST /api/sdui/actions`; `bottomActions` items are concrete `ButtonNode` objects (no `"type"` field), whereas `button` nodes inside `root` include `"type": "button"` |
| `SduiActionRequest` | `contractVersion: Version` (JSON `"1.0.0.0"`), `nodeId: string`, `moduleId: string`, `command: string`, `payload?: object`, `confirmedInput?: string` | Request body for `POST /api/sdui/actions` |
| `SduiBadge` | `label: string`, `tone: SduiTone`, `showDot: bool` | Compact status pill used on screens & cards |
| `SduiIcon` | `url?: string`, `fallback: string`, `tintable: bool` | Dynamic remote SVG (Yandex Object Storage) rendered via Coil 3 with local vector fallback |
| `SduiMenuItem` | `label: string`, `icon?: SduiIcon`, `tone: "neutral" \| "error"`, `action: SduiAction` | Item inside a `⋮` overflow dropdown menu |
| `SduiConfirmation` | `title: string`, `subtitle?: string`, `message: string`, `tone: SduiTone`, `summary?: SduiSummaryItem[]`, `requireInput?: string`, `inputHint?: string`, `confirmLabel: string`, `cancelLabel: string` | Configurable confirmation dialog shown before invoking risky/destructive actions |
| `SduiTone` | `"neutral" \| "accent" \| "ok" \| "warn" \| "error"` | Semantic palette key mapped to Dark/Light theme tokens |
| `SduiStatusDot` | `"ok" \| "warn" \| "error" \| "offline"` | Corner dot on circular node/module avatar or leading indicator on `list_row` |

## 4. Actions (`SduiAction`, discriminator: `"type"`)

| `type` | Fields | Behavior |
|---|---|---|
| `navigate` | `route: string` | Opens target SDUI screen route in Android Navigation Compose |
| `invoke` | `nodeId: string`, `moduleId: string`, `command: string`, `payload?: object`, `risk: "safe" \| "confirm" \| "biometric"`, `confirmation?: SduiConfirmation` | Executes command via `POST /api/sdui/actions`; gates on confirmation dialog / `BiometricPrompt` when `risk != "safe"` |
| `copy` | `value: string`, `toast?: string` | Copies `value` to clipboard locally on client |
| `refresh` | *(none)* | Reloads the current SDUI screen in place without duplicating the navigation backstack |
| `open_url` | `url: string` | Opens an external `https://` URL in the system browser |

## 5. `UiNode` Catalog (v1 Core, discriminator: `"type"`)

| `type` | Key Fields | Visual Role |
|---|---|---|
| `column` | `spacing?: int`, `children: UiNode[]` | Vertical layout stack (default spacing `12dp`) |
| `row` | `spacing?: int`, `align?: "start" \| "center" \| "end" \| "spaceBetween"`, `children: UiNode[]` | Horizontal layout stack (default spacing `8dp`) |
| `card` | `title: string`, `subtitle?: string`, `icon?: SduiIcon`, `statusDot?: SduiStatusDot`, `badge?: SduiBadge`, `tone?: SduiTone`, `action?: SduiAction`, `menu?: SduiMenuItem[]`, `chips?: string[]`, `children: UiNode[]` | Primary Graphite Tonal surface (`14dp` radius); whole card triggers `action` on tap; secondary actions live in `⋮` (`menu`) |
| `text` | `value: string`, `style?: "title" \| "subtitle" \| "body" \| "label" \| "mono" \| "caption"`, `tone?: SduiTone` | Typography primitive mapped to `Inter` / `JetBrains Mono` scale |
| `badge` | `label: string`, `tone?: SduiTone`, `showDot?: bool` | Standalone status pill |
| `button` | `label: string`, `icon?: SduiIcon`, `variant?: "primary" \| "secondary" \| "destructive"`, `action: SduiAction` | Tactile `12dp` action button |
| `divider` | *(none)* | `1dp` hairline horizontal separator (`border/subtle`) |
| `key_value` | `label: string`, `value: string`, `monospace?: bool`, `copyable?: bool` | Structured spec row with optional copy icon (`CoreDiagnostics`, stack details) |
| `metric_bar` | `label: string`, `valueText: string`, `percent: int`, `tone?: SduiTone` | Labeled horizontal progress bar (`0..100`, CPU / RAM / storage) |
| `list_row` | `title: string`, `subtitle?: string`, `statusDot?: SduiStatusDot`, `statusLabel?: string`, `trailingText?: string`, `action?: SduiAction`, `menu?: SduiMenuItem[]` | Compact hairline-friendly row inside a card (containers, modules, processes) |

## 6. Planned Phase 2–3 Extensions (Forward-Compatible)
Clients on v1 must tolerate these future node types via `UiNode.Unknown` until implemented in Phase 2 (`02.08`):
- `sparkline_group` — Fleet CPU/RAM dual sparkline summary card.
- `line_chart` — Multi-series time-window chart (`15m` / `1h` / `6h`).
- `log_block` — Scrollable monospace log tail viewer for Docker / incidents.
- `section` — Titled collapsible section container.

## 7. Golden Fixtures in `contracts/sdui/v1/`
- `nodes-screen.json` — Fleet overview (`GET /api/sdui/nodes`).
- `diagnostics-screen.json` — Read-only `CoreDiagnostics` screen with Device, DockCore Agent and Runtime cards. No menus, actions or copyable rows.
- `module-screen.json` — Sample `System` screen covering `key_value`, `metric_bar`, and menu actions.
- `incident-screen.json` — Docker stack degraded incident screen with `list_row` containers, sticky `bottomActions`, and rich `SduiConfirmation` (`requireInput`).
- `unknown-node-fallback.json` — Screen containing future/unrecognized `UiNode` types (`line_chart`, `future_widget`) to verify graceful `UiNode.Unknown` fallback.
- `action-request.json` — `POST /api/sdui/actions` request payload.
