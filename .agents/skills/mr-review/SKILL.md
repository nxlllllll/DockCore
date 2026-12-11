---
name: mr-review
description: >-
  Run a 4-agent consensus GitLab Merge Request review for DockCore
  (nxlllllll/dockcore) covering bugs, security, SDUI contracts, ADR compliance,
  and production risks; block the CI pipeline and post resolvable threads only
  for verified multi-agent consensus blockers, or approve and unlock
  ai-review-gate when clean. Merges only when explicitly requested by the user.
---

# DockCore Merge Request Consensus Review & Pipeline Gate

Perform a high-signal, low-noise code and risk review of a **DockCore** (`nxlllllll/dockcore`) GitLab Merge Request using **4 independent subagent reviewers** and GitLab MCP tools. Only findings corroborated by **consensus (`>= 2/4` reviewers)** and verified against the code can fail the review — eliminating single-model hallucinations and nitpick noise.

## DockCore Baseline

- **GitLab Project:** `nxlllllll/dockcore` (default `project_id` when not provided).
- **Branch Flow:**
  - Feature/fix/chore/plugin branches (`feat/*`, `fixes/*`, `chore/*`, `plugins/*`, etc.) merge into `dev` via MR.
  - Protected `master` receives merges **only from `dev`** (triggers Release artifacts + GitHub Push Mirror). Flag direct non-`dev` MRs into `master` as a **BLOCK** unless explicitly authorized by the user.
- **Project Source-of-Truth Docs:** `AGENTS.md`, `android/AGENTS.md`, `docs/DECISIONS.md` (ADR-001–ADR-006), `docs/SYNC.md`, `BannedSymbols.txt`, `Directory.Build.props`, `Directory.Packages.props`, `android/gradle/libs.versions.toml`, `.gitlab-ci.yml`, `contracts/sdui/v1/`.

## Operating Modes

1. **Review & Gate (Default):** Run deterministic pre-flight checks + 4-agent consensus audit -> on **BLOCK**, post verified consensus blockers, unapprove, and keep/cancel the pipeline -> on **PASS**, post summary, play `ai-review-gate`, and approve. **Do NOT merge** until the user explicitly asks.
2. **Review & Merge (Explicit Opt-In Only):** Only if the user explicitly requests merging (e.g., "review and merge", "approve and merge", "ревью и смержи", or a follow-up "merge it"), arm auto-merge after **PASS**.

## Workflow

### 1. Gather MR Context & DockCore Rules (Orchestrator)

1. Identify the target MR (`url`, or `project_id: "nxlllllll/dockcore"` + `merge_request_iid`). If omitted, call `list_merge_requests(project_id="nxlllllll/dockcore", state="opened")` and ask the user to confirm if multiple MRs are open.
2. Read current local repo rules that apply to the changed areas:
   - Always: `docs/DECISIONS.md`, `docs/SYNC.md`, `AGENTS.md`.
   - If `.NET` files changed (`sdk/`, `shared/`, `backend/`, `agent/`, `modules/`, `tests/`, root build props): `BannedSymbols.txt`, `Directory.Build.props`, `Directory.Packages.props`.
   - If `android/` changed: `android/AGENTS.md`, `android/gradle/libs.versions.toml`.
   - If `contracts/sdui/v1/` changed: read the golden JSON files and verify both `.NET` and Android sides.
3. Fetch MR metadata and facets once via `get_merge_request`:
   - Call 1: `include: ["diffs", "commits", "discussions", "pipelines", "approvals", "conflicts"]`, `detail: "stats"`.
   - Call 2: `include: ["diffs"]`, `detail: "full_patch"` (GitLab MCP requires `full_patch` with `diffs` alone). Paginate with `diffs_after` until all files are collected. If `diffsOverflow` is true, read omitted files via `get_repository_file` or local `git diff`.
4. Record the exact 40-character `diffHeadSha`. Pin this SHA on `approve` and `accept_merge_request` so unreviewed commits can never slip in.
5. **Local workspace freshness check:** Compare local `git rev-parse HEAD` with `diffHeadSha`. If they differ (e.g., reviewing an MR pushed from the other IDE/branch while local workspace is on `dev`), record `LOCAL_WORKSPACE_STALE=true` and do **NOT** trust local disk copies of MR-modified files. Fetch surrounding file context at `diffHeadSha` via `get_repository_file(..., ref=diffHeadSha)` or `git show origin/<sourceBranch>:<path>`.

### 2. Deterministic Pre-Flight & Pipeline Checks

These are factual gates (no voting required). Inspect the latest MR pipeline via `get_pipeline(id="nxlllllll/dockcore", pipeline_id=..., include=["jobs"])`:
- **Draft / WIP:** Still run the review to give actionable feedback, but NEVER approve, play `ai-review-gate`, or merge a Draft MR.
- **Branch policy:** Target is `master` and source is not `dev` (unless user explicitly overrides for a hotfix) -> deterministic **BLOCK**. Note: `ai-review-gate` on `master` can never be skipped (`skip-review` only applies to non-`master` MRs).
- **Merge conflicts:** Non-empty `conflicts` or unmergeable conflict state -> deterministic **BLOCK**.
- **Pipeline SHA mismatch:** Latest pipeline SHA != `diffHeadSha` -> do NOT unlock gate or approve until a pipeline for `diffHeadSha` exists.
- **Automated verify jobs (`dotnet-verify`, `android-verify`, `infra-verify`):**
  - Any non-manual job **failed** -> inspect log tail with `get_job(include=["log"], from="end", byte_limit=32000)`, capture root cause as a deterministic **BLOCK**.
  - Any non-manual job **running / pending** -> report pending and do NOT unlock `ai-review-gate` or approve until automated checks finish.
- **Prior unresolved discussions:** Pass existing unresolved threads (including `discussion_id`, file/line, and body) to the reviewers so they explicitly report whether each prior issue was genuinely fixed or still open.

### 3. Launch 4 Independent Reviewers in Parallel

Prepare one shared review snapshot so all 4 reviewers evaluate the exact same input:
- If the full diff is `<= 300` lines, inline it directly in the reviewer prompts.
- If larger, write the MR metadata, relevant rules summary, unresolved discussions, and full diff patch to a scratch file inside the conversation scratch directory and pass its absolute path to all 4 reviewers.

Launch **4 read-only `research` subagents concurrently** in a **single** `invoke_subagent` call (`TypeName: "research"`, `Model: "inherit"`).

All 4 reviewers MUST:
- Read `.agents/skills/mr-review/references/risk-checklist.md` and audit the **entire diff** across all risk categories (overlapping coverage is intentional so real defects get independently corroborated).
- Inspect surrounding repository files to verify callers, types, DI registrations, SDUI contracts, or tests before reporting anything — if `LOCAL_WORKSPACE_STALE=true`, rely on the diff snapshot / MR-head file contents provided by the orchestrator rather than stale local files on disk.
- Work **independently** (no coordination before submitting findings).
- Follow the Anti-Noise Rules: skip style/formatting nits (including Kotlin formatting — intentionally deferred in `android/AGENTS.md`) and speculative micro-optimizations; return `NO_BLOCKERS` if the diff is clean.

Assign complementary primary analytical lenses:
1. **`Correctness & Reliability Reviewer`** — primary focus: logic bugs, nullability, edge cases, `.NET` runtime-async / Kotlin coroutines & structured concurrency, error handling, resource lifetimes, SignalR/SSE cancellation & disconnects, and verifying that new/changed method summaries are concise and truthfully match actual behavior; full pass over critical/high risks.
2. **`Security & Trust Boundaries Reviewer`** — primary focus: authn/authz/IDOR, Agent pairing & PC control plane trust boundaries, secrets/credentials, SQL/shell/path injection, unsafe deserialization, Android manifest/WebView/cleartext security, Docker/CI injection; full pass over critical/high risks.
3. **`Architecture, Contracts & Data Reviewer`** — primary focus: `contracts/sdui/v1/` golden JSON sync & forward compatibility (`[SduiNode]` / `UiNode.Unknown`), ADR-001–ADR-006 compliance, `:core-sdui` vs `:app` isolation, `BannedSymbols.txt`, CPM / `libs.versions.toml`, PostgreSQL/DbUp migration safety, and API/method summary clarity; full pass over critical/high risks.
4. **`Adversarial Production Skeptic & Test Auditor`** — primary focus: end-to-end production failure modes (retries, idempotency, partial failures, OOM/N+1/DoS, rolling-deploy & rollback compatibility) and **rigorous test audit** (verifying tests genuinely catch regressions and real failure modes rather than being hollow "tests for the sake of tests"); full pass over critical/high risks.

Require every reviewer to return structured entries only:
```text
FINDING:
- file: <path>
- lines: <line or range in new/old file>
- symbol: <class/method/function or N/A>
- category: <Security | Correctness | Concurrency | Data | Contract | Architecture | Performance | Reliability | Infra | Testing | Docs>
- severity: <CRITICAL | HIGH | MEDIUM | LOW>
- blocking: <true | false>
- root_cause: <1 sentence describing the exact defect>
- failure_scenario: <concrete production impact / how it breaks>
- fix: <minimal concrete fix>
```
If no findings exist, the reviewer returns `NO_BLOCKERS`.

### 4. Consensus Aggregation & Evidence Verification (Orchestrator)

Wait for all 4 subagents to complete, then aggregate rigorously:

1. **Cluster by Root Cause:** Merge findings from different reviewers that describe the same underlying defect (same file + overlapping line range/symbol + same root cause), even if phrased differently or tagged under different categories.
2. **Apply Consensus Threshold:**
   - **`>= 2/4` reviewers flag the same issue as `blocking: true`:**
     - **Verify evidence directly** against the diff and local codebase. If the flagging reviewers misread the code -> discard as a verified false positive.
     - Otherwise -> **CONFIRMED BLOCKER**. Assign consensus (median/majority) severity and record vote count (e.g., `3/4`).
   - **Exactly `1/4` reviewer flags a `CRITICAL` issue (escalation check):**
     - Do **NOT** block automatically on a single opinion, and do **NOT** blindly drop a potential secret leak, auth bypass, or data-loss bug.
     - First inspect the exact code directly. If clearly wrong -> drop immediately.
     - If plausible -> send a targeted verification prompt via `send_message` to 2 of the other reviewers with the exact code snippet and claim, asking each to independently reply `CONFIRM` or `REFUTE` with proof.
     - Promote to **CONFIRMED BLOCKER** **only if total confirmations reach `>= 2/4`**; otherwise drop it.
   - **Exactly `1/4` reviewer flags `HIGH`, `MEDIUM`, or `LOW`:**
     - **Drop from blockers** (uncorroborated single-agent noise; do NOT open a GitLab thread).
   - **`>= 2/4` reviewers flag the same `LOW` / non-blocking issue:**
     - Never blocks the MR; may optionally be listed briefly in the non-blocking summary note only if genuinely useful.
3. **Determine Overall Risk Level & Verdict:**
   - **Risk Level:** `CRITICAL`, `HIGH`, `MEDIUM`, or `LOW` based on confirmed findings + blast radius of changed areas (auth/pairing, Agent command execution, `contracts/sdui/v1/`, DbUp migrations, `.gitlab-ci.yml`).
   - **VERDICT: BLOCK** if there is `>= 1` **CONFIRMED BLOCKER** (`>= 2/4` verified) OR any deterministic pre-flight blocker (failed CI, merge conflicts, invalid target branch, unresolved blocking prior thread).
   - **VERDICT: PASS** if there are `0` Confirmed Blockers AND all deterministic pre-flight checks passed on `diffHeadSha` (not Draft, valid branch flow, no conflicts, verify CI green for `diffHeadSha`).

### 5. Execute Verdict in GitLab

> **GitLab MCP constraint:** Never start any comment, verdict, or summary line with `/` (GitLab MCP rejects lines starting with `/` to prevent quick actions). Never use `file:///` links in comments (use backticks for file paths).

#### Path A — VERDICT: BLOCK

1. **Post ONLY Confirmed Blockers (and deterministic CI/conflict/branch blockers) as resolvable comments:**
   - Prefix each finding clearly with severity and consensus votes, e.g. `[HIGH | 3/4 reviewers]`.
   - **Deduplicate on re-review:** Before opening a new thread, check existing open `discussions`. If an unresolved thread already tracks the same file/root cause, update it via `reply_discussion` instead of posting a duplicate thread.
   - **Diff-hunk guard (prevents `submit_review` 400 errors):** Every `new_line` / `old_line` passed to `submit_review` or `create_diff_note` MUST exist inside the fetched `full_patch` diff hunks for that file. If a finding references a line outside the diff hunks (e.g., an untouched caller or missing registration in another part of the file), post it as an MR-level resolvable thread via `create_note(resolvable=true)` citing the exact file and line in backticks.
   - For 1–20 in-hunk line comments on non-renamed files, call `save_merge_request_review` with `method: "submit_review"`, `comments: [...]` (include `suggestion` when a clean drop-in fix exists), `verdict: "BLOCKED — Changes Requested"`, and a concise `summary` stating Risk Level, consensus (`4 reviewers`), and blockers.
   - For renamed files, use `create_diff_note` with explicit `old_path` and `new_path`.
   - For MR-level blockers (e.g., failed CI, merge conflict, branch policy, out-of-hunk defects), post a resolvable thread via `save_merge_request_review(method="create_note", resolvable=true, body="...")`.
2. **Revoke prior approval (if any):** If the authenticated user previously approved the MR, call `save_merge_request_review(project_id="nxlllllll/dockcore", merge_request_iid=..., method="unapprove")`.
3. **Keep the pipeline blocked:**
   - NEVER play `ai-review-gate`.
   - When `verify` jobs are still `running`/`pending`, do **NOT** cancel the pipeline so automated build/test diagnostics finish and remain visible; `ai-review-gate` (`allow_failure: false`) will automatically hold the pipeline in `blocked` state.
   - When the pipeline is already in `manual`/`blocked` state waiting on `ai-review-gate`, leave `ai-review-gate` unplayed (GitLab blocks merging on non-`success` pipelines, and `cancel` is rejected on non-running pipelines). If you must explicitly cancel a stuck non-verify pipeline, always pass `project_id: "nxlllllll/dockcore"` alongside `pipeline_id` and `action: "cancel"`.

#### Path B — VERDICT: PASS

1. **Resolve verified-fixed prior review threads:**
   - For every unresolved discussion from an earlier review that the reviewers + orchestrator verified as genuinely fixed in `diffHeadSha`, reply briefly (`Verified fixed in <short-sha>.`) via `save_merge_request_review(method="reply_discussion", ...)` and resolve it via `save_merge_request_review(method="resolve_discussion", discussion_id=..., resolved=true)`.
   - Never resolve a thread whose defect was not genuinely fixed — an unfixed prior blocker keeps the verdict at **BLOCK**.
2. **Post a non-blocking summary comment:**
   - Call `save_merge_request_review(method="create_note", resolvable=false, body="...")` with Risk Level, consensus summary (`4 reviewers, 0 confirmed blockers`), verified CI jobs, resolved prior threads (if any), and optional concise `LOW` notes if any reached consensus.
   - Never open resolvable threads for non-blocking remarks.
3. **Unlock the review gate:**
   - Locate `ai-review-gate` (`status: "manual"`) in the latest MR pipeline for `diffHeadSha`.
   - Inspect it via `get_job`, then play it via `save_pipeline_job(project_id="nxlllllll/dockcore", job_id=...)`.
   - If `ai-review-gate` already succeeded automatically (e.g., `skip-review` on a non-`master` MR) or is not yet configured in `.gitlab-ci.yml` on this branch, note that in the user report.
4. **Approve the MR:**
   - Call `save_merge_request_review(project_id="nxlllllll/dockcore", merge_request_iid=..., method="approve", sha=diffHeadSha)`.
   - If GitLab refuses self-approval (MCP user == MR author with "Prevent approval by author" enabled), note that clearly in the report instead of failing the review.
5. **Merge (ONLY when explicitly requested by the user):**
   - **Default:** Stop after approval + `ai-review-gate` unlock and wait for a separate merge command.
   - **When user explicitly asked to merge:**
     - **Protected branch guard:** ALWAYS set `should_remove_source_branch: false` when `source_branch` is `dev` or `master` (or `main`/`release/*`). Set `true` only for ephemeral branches (`feat/*`, `fixes/*`, `chore/*`, `plugins/*`, etc.) unless the user specifies otherwise.
     - Call `accept_merge_request(project_id="nxlllllll/dockcore", merge_request_iid=..., sha=diffHeadSha, strategy="merge_when_checks_pass", should_remove_source_branch=...)`.

### 6. Report to User

Provide a concise structured summary:
- **MR:** `!<iid>` title, `source -> target`, `diffHeadSha` (short SHA)
- **Verdict & Risk:** `PASS` / `BLOCK` | Risk: `LOW` / `MEDIUM` / `HIGH` / `CRITICAL`
- **Consensus Summary:** `4` reviewers ran; `N` confirmed blockers (`>= 2/4`), `M` uncorroborated `1/4` items filtered out (plus outcome of any `1/4 CRITICAL` cross-check)
- **CI Pipeline:** status of `dotnet-verify` / `android-verify` / `infra-verify` + `ai-review-gate` action
- **Confirmed Blockers:** grouped by severity with vote count, file, line, concrete failure scenario, and minimal fix (or "No confirmed blockers")
- **GitLab Actions Taken:** comments posted, gate played/blocked, approval status, merge status
