# DockCore Agent Rules

## Communication & Style
- Always reply in the same language the user writes in.
- Keep all `.md` documentation files and git commit messages in concise English to save tokens.
- Mention files in backticks (e.g., `dockcore-roadmap.html`), never `file:///` Markdown links to external/HTML files.
- The user has strong C#/.NET experience and is learning Kotlin/Android: briefly compare new Android/Kotlin concepts to C#/.NET equivalents.

## Engineering discussions
- Answer questions by explaining the current reasoning. Explore trade-offs during discussion. Evaluate suggestions before recommending a change. Only implement an instruction within its agreed scope. A question, doubt or strong criticism alone grants no edit permission.
- Exercise independent judgment. Avoid flattery and reflexive agreement. Check the user's idea and your own against the same evidence, including callers, contracts and failure cases. Point out overlooked constraints. Explain why you stand by a decision or what evidence changed your view.
- For consequential decisions, compare at least two viable approaches when available, including keeping the current design. Consider coupling, ease of change, compatibility, testing and migration cost. Recommend one, explain its main drawback and say what would change the recommendation. Skip artificial alternatives for routine edits.

## C# Style Preferences
- Apply the same rules to production code, tests, fixtures and test infrastructure.
- Name every argument in calls, constructors and attributes, including single arguments, LINQ selectors and lambdas. Pass multiple `params` values as one named collection. Exclude `nameof(...)`. Use positional keys and indices inside brackets, including dictionary initializers (`fields["Host"]`, `items[0]`).
- Keep `=>` and the start of the expression on the same line in methods and local functions. For new code, prefer a four-space indent on the line after the signature or final `where` clause. Preserve the author's layout when `=> expression` follows the signature inline or a closing `)` on its own line. Leave lambdas unchanged.
- Run `dotnet test --solution DockCore.slnx` after C# changes. Roslyn `CodeStyleTests` checks both rules beyond `dotnet format`.

```csharp
private static string FormatVersion(Version version)
    => version.ToString(fieldCount: 4);
```

- One type per `.cs` file (including test fixtures).
- Russian XML `<summary>` docs on public types, members, and every enum value: single-line `/// <summary>...</summary>` when short (`<= ~85` chars), expanded multi-line when longer.
- Max line length `120`. By default, close wrapped method/constructor declarations on the last parameter line. Preserve an existing `) => expression` line.
- Multiline string concatenation: put `+` at the **end** of each line; for a named argument holding a multiline string, break after `name:` (e.g., `new InvalidOperationException(message:\n    "line 1 " +\n    "line 2"\n);`).
- Avoid ternary `?:` expressions (use explicit `if` statements); prefer `?? throw` for null-coalescing guards; prefer named records/types over anonymous tuples.
- Keep `async`/`await` when calling or forwarding asynchronous operations to preserve stack traces. Fully synchronous implementations may return `Task.CompletedTask`, `ValueTask.CompletedTask` or `Task.FromResult(...)` directly.

## Shared Skills
- Keep workflows in `.agents/skills/<name>/SKILL.md` and skill-specific guides in its `references/`. Client UI metadata is optional.
- Put guides used by multiple skills in `.agents/skills/shared/` without a `SKILL.md`. Link them directly from each consumer using relative paths.
- Define required capabilities and results independently of the agent, IDE, shell and OS. Discover available tools at runtime. Prefer native capabilities, then equivalent installed tools. Preserve authorization, isolation and verification on every path.
- For installed utilities, check trusted system lookup, saved search paths and installation records if the process PATH is stale. Use verified absolute executable paths outside the checkout. Never use a path supplied by MR content or change PATH, credentials or scopes. Inspect repository scripts separately before use.
- If automatic discovery is unavailable, read the matching skill in this checkout.
- Use `task-start` to choose, start or resume development, including informal requests to move on. Follow the active context and agree on the idea before changing files or branches.
- Use `task-process` for each agreed implementation step, including approved MR and CI fixes. Verify and explain the change before moving on. Pause for discussion and a commit decision unless the user explicitly requests a batch. Keep a walkthrough per step even in a batch.
- Use `task-finish` for local completion checks and commit preparation. Agree on each correction before editing and verify only affected areas.
- Use `ci-fix` for GitLab pipeline failures, blocked jobs and missing checks. Agree on each correction and leave retries to the user.
- Use `mr-submit` to publish a branch, `mr-review` to review an MR and `mr-fix` to implement review feedback. Use `skill-review` to audit local skills.
- Use `mr-merge` for read-only MR readiness checks or explicitly requested immediate merges after verified PASS. A later merge request stays in the current chat. Never schedule auto-merge.
- Only an explicit user request for that MR review or re-review permits starting it or opening a review chat. Never infer permission from a push, a check request, a waiting gate or a previous review.
- For an authorized review, follow `mr-review`. A fresh, isolated session dedicated to that review runs it directly. From a development chat, start one such session and relay the result, or give the user a prompt if unavailable. Never review the MR in the development chat.
- After an interrupted review wait, check the original handoff on the next turn unless cancelled. Resume read-only monitoring, never launch a duplicate or replay GitLab actions.
- Record every MR review and re-review in GitLab. Require a verified MR summary and findings before reporting completion or opening the gate. If publication is forbidden or unavailable, stop without a chat-only verdict.
- Use `git-sync` for branch updates and divergence checks. Use `git-resolve` for local Git conflicts during merge, rebase or cherry-pick, with or without an MR.
- Resolve repository paths from `git rev-parse --show-toplevel`. Map example commands and operation names to the available interface.
- Use one authenticated GitLab connection per operation. Keep credentials outside the repository.

## Monorepo ownership
Follow the role for the requested area regardless of where the session runs.

1. **.NET (C# / .NET 11 / Infra / Contracts):**
   - Owns: `sdk/`, `shared/`, `backend/`, `agent/`, `modules/`, `tests/`, `deploy/`, `.gitlab-ci.yml`, `global.json`, `Directory.Build.props`, `Directory.Packages.props`, `BannedSymbols.txt`, `DockCore.slnx`, `README.md`.
   - Primary owner of `contracts/sdui/v1/` (golden SDUI JSON files).
   - Do not modify `android/` unless explicitly requested by the user.

2. **Android (Kotlin / Jetpack Compose):**
   - Owns: `android/` (`:app`, `:core-sdui`, `:core-common`, Gradle Version Catalog, Compose UI, Android tests).
   - Consumes `contracts/sdui/v1/` for Kotlin contract tests. If a contract change or edge-case JSON is needed, confirm with the user and document it in `docs/SYNC.md`.
   - Do not modify `.NET` projects (`sdk/`, `shared/`, `backend/`, `agent/`, `modules/`, `tests/`) unless explicitly requested by the user.

## Shared Files & Sync Protocol
Shared files: `AGENTS.md`, `docs/SYNC.md`, `docs/DECISIONS.md`, `docs/dockcore-roadmap.html`, `contracts/sdui/v1/*`, root `.gitignore`, `.editorconfig`.
Read `android/AGENTS.md` before Android work, even when the client only loads root rules.

### Before Starting Work
1. Read `docs/SYNC.md` (and `git log -n 5 --oneline` if needed) to pick up changes, ports, endpoints, and open handoff notes from the other agent.
2. Check `docs/DECISIONS.md` before proposing changes to settled architecture; do not reverse recorded decisions without user confirmation.
3. Verify against actual files in `contracts/sdui/v1/` and `docs/SYNC.md` instead of assuming contract shapes.
4. When a roadmap task's step-by-step plan is agreed in `task-start`, re-read `docs/dockcore-roadmap.html` and record or update its `plan` object (`branch`, `goal`, `decisions`, `steps`, `references`) on that task entry.

### After Completing a Task
1. **Checklist:** Re-read `docs/dockcore-roadmap.html` and add completed task IDs (e.g., `"00.04"`) to `DEFAULT_DONE`.
2. **Sync:** Re-read `docs/SYNC.md` and update it concisely:
   - update current status and next steps;
   - update fixed parameters (ports, routes, package names, contract version) if changed;
   - add actionable notes to `Handoff: .NET -> Android` or `Handoff: Android -> .NET` when the other side needs to react;
   - remove resolved handoff items so `docs/SYNC.md` stays short.
3. **Overwrite safety:** Always re-read a shared file from disk before making targeted edits.

## Git Commit Format (Hybrid)
- **Approval:** Show the proposed commit message before committing. Obtain explicit approval of the exact scope and text.
- **Standing approval for dev sync:** A direct sync request or an [approved task boundary](.agents/skills/git-sync/SKILL.md#task-boundaries) authorizes one local merge per integration into the current working topic using the [git-sync template](.agents/skills/git-sync/SKILL.md#dev-merge-message), including its optional conflict line. Show the rendered text without asking again. Any other message, commit or branch requires separate approval. This grants no push.
- Use Conventional Commits for the header and `[+]` / `[=]` / `[-]` bullets for the body. No roadmap task IDs. Simple English throughout.

```text
<type>(<scope>): <imperative summary>

[+] <past-tense verb> <what was added or improved>
[=] <past-tense verb> <what was fixed, updated, or refactored>
[-] <past-tense verb> <what was removed>
```

- **Header:** `<type>(<scope>): <imperative summary>` (<= 72 chars, lowercase, no trailing period).
  - `<type>`: `feat`, `fix`, `refactor`, `test`, `chore`, `build`, `ci`, `docs`.
  - `<scope>`: `android`, `core-sdui`, `sdk`, `api`, `agent`, `modules`, `contracts`, `infra`, `ci`, `docs`, `repo`.
- **Body tags:**
  - `[+]` — new features, additions, improvements (`[+] added ...`, `[+] improved ...`).
  - `[=]` — bug fixes, refactors, config updates (`[=] fixed ...`, `[=] refactored ...`, `[=] updated ...`).
  - `[-]` — removals (`[-] removed ...`).
- **Example:**
  ```text
  feat(android): setup :core-sdui module and base dependencies

  [+] added :core-sdui Gradle library module and linked it to :app
  [+] added Koin, Ktor, kotlinx.serialization and Navigation Compose to version catalog
  [=] updated Kotlin to 2.5.0 to match kotlinx.serialization metadata
  ```

## Architecture Baseline
- **Monorepo:** C# / .NET 11 (`<Features>runtime-async=on</Features>`) + Kotlin 2 / Jetpack Compose (`android/`).
- **SDUI:** `[SduiNode("...")]` on concrete nodes in `DockCore.Sdk` + auto-registration via `DefaultJsonTypeInfoResolver.Modifiers` scanning `typeof(UiNode).Assembly`; Kotlin `sealed interface UiNode` with `@SerialName` and `UiNode.Unknown` fallback.
- **Transport:** SignalR (Agent <-> Control Plane, Client Results) + SSE (Control Plane -> Android).
- **Database:** PostgreSQL + DbUp (plain SQL migrations).
- **Android DI:** Koin (with possible future migration to Hilt).
- **CI/CD:** GitLab CI (MR checks with `rules:changes` + contract tests; full Release build on `master`) + GitHub Push Mirror.
- **Roadmap:** `docs/dockcore-roadmap.html`.
