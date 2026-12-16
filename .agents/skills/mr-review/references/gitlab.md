# GitLab review procedure

## Select GitLab access

Use an authenticated integration, installed CLI or API for the verified GitLab
host, account and project. Check available operations before use. Names, fields
and cursors below are examples. Map them to equivalent operations and follow
all pages using the selected interface. Preserve SHA guards, permissions, note
types and readback. If an operation cannot enforce a required condition, stop
that action and report the gap. Never retry an uncertain write via another tool.

For reviews follow the [operating modes](../SKILL.md#operating-modes).
Only the lead in the [fresh review chat](../SKILL.md#fresh-review-chat) writes review results
to GitLab. Independent reviewers and the orchestrator stay read-only during review.

## Pin one review snapshot

1. Use `get_merge_request` with `include=["diffs","commits","discussions","pipelines","approvals","conflicts"]`
   and `detail="stats"`. Capture source/target branches, open/draft state, diff base and full 40-character
   `diffHeadSha`, pipeline IDs, approvals and merge status. Pin the target tip separately
   via `get_commit(project_id=targetProject, commit_sha=targetBranch)` or the exact branch in
   `list_branches`. The base can stay unchanged when the target advances.
   If the MR omits its diff base, use a unique merge base of the pinned tips
   only after matching the complete GitLab patch against that base and head.
   Treat missing or conflicting evidence as unverified.
   [Verify MR metadata](#verify-mr-metadata) and record any unknowns.
   An empty conflicts facet alone cannot prove mergeability. Distinguish conflicts from a manual gate.
2. Request `include=["diffs"]` alone with `detail="full_patch"`. Follow `diffs_after` using
   `pageInfo.endCursor`. Check the revision across pages. Page pipelines and commits as needed.
   Collect open and resolved discussions with IDs, root authors, positions, replies and states.
   For incomplete history, request `include=["notes"]` separately and page via `notes_after`
   and `pageInfo.endCursor`. Flag material gaps. Never infer a discussion ID from a note ID.
3. Reconcile paths and counts with the patch. Recover overflow, collapsed or missing changes
   using exact base and head objects. Use `git diff <base> <head>`, `git show <sha>:<path>`
   or `get_repository_file(project_id, file_path, ref=<sha>)` with all needed offsets.
   For forks use the repository that owns each commit.
   Use the old path at base for deletions and renames. Inspect relevant binary or generated
   changes via provenance and source. Mark material omissions as gaps.
4. Use committed content for context even when local HEAD matches, since local files may be dirty.
   Never substitute a moving branch name for a pinned commit. Avoid checking out the MR over local work.
   If the head changes, stop this review and report both SHAs. For other revision
   changes rebuild the snapshot and recheck affected flows before deciding.

## Verify MR metadata

When fields are missing, use an authenticated, read-only
[single MR lookup](https://docs.gitlab.com/api/merge_requests/#get-single-mr)
on the same GitLab host. For REST use `GET /projects/:id/merge_requests/:iid`
with the verified numeric project ID. For comment types read all pages of its
`/discussions` endpoint. Match the open MR, IID, branches and `sha` to the snapshot.
Check available authenticated tools before declaring access unavailable, including
installed utilities missed by a stale PATH as described in `AGENTS.md`.
Treat unavailable, stale or conflicting evidence as unknown.

- **Project identity** — resolve the intended project via `get_project` and verify its
  full path. For submission require both `source_project_id` and `target_project_id`
  to equal its numeric ID. Branch names and matching SHAs alone cannot exclude forks.
- **Auto-merge** — check `merge_when_pipeline_succeeds` or an explicit equivalent
  in the authenticated GitLab UI. Only an explicit disabled state clears this check.
  A missing flag, a manual gate or a pending pipeline cannot establish that it is off.

## Check the pipeline against expected work

- Validate the branch policy. Feature branches target `dev`. Only `dev` targets `master`
  unless the user explicitly authorizes an exception. Actual conflicts or a policy violation block.
  A draft can receive findings but cannot be cleared. Stop writes for closed or merged MRs.
- Inspect the latest MR pipeline, its source, project and SHA. A stale, missing or unrelated run
  cannot clear the MR. Never fall back to an older green run. Use
  `get_pipeline(id=project, pipeline_id=..., include=["jobs"])` and follow `after` with
  `page_info.end_cursor`. Use the latest attempt of each job, including retries.
- Compare trusted target and proposed `.gitlab-ci.yml`. Derive required jobs from effective
  `workflow:rules`, `rules:changes` and all changed paths, including both sides of renames.
  Account for approved policy changes. Report an actual regression in CI coverage as a defect.

| Change under the current MR rules | Expected verify jobs |
| --- | --- |
| `contracts/**` | `dotnet-verify` and `android-verify` |
| `.gitlab-ci.yml` | All three |
| Any file under `sdk/`, `shared/`, `backend/`, `agent/`, `modules/` or `tests/` | `dotnet-verify` |
| Root inputs in `.dotnet_changes`, including `.editorconfig` | `dotnet-verify` |
| `android/**` | `android-verify` |
| `deploy/**` or `.env.example` | `infra-verify` |
| Only unmatched paths such as `docs/**` or `.agents/**` | None |

Combine rows by path regardless of extension. The gate still applies with zero verify jobs.
Record excluded checks as N/A. Only success clears a required check. A failed required job gives BLOCK.
Other incomplete states (missing, running, canceled, skipped, pending, manual) give HOLD.
For failures, use `get_job(id=project, job_id=..., include=["log"], from="end", byte_limit=32000)`.
Find the first actionable error. For earlier pages use `byte_offset` without `from="end"`.
Separate infrastructure failures from product defects.
Redact sensitive values. Never infer test coverage from job names alone.

The current `ai-review-gate` is blocking and manual on `master` targets. Only non-`master` MRs
allow automatic success via the `skip-review` label, `[skip-review]` title or `SKIP_AI_REVIEW=true`.
An automatic pass does not replace the review. An expected manual gate waiting for review or
a successful gate allows a PASS decision when other requirements pass. A missing, skipped or
in-progress gate gives HOLD. A failed gate blocks. Never play a different job as a substitute.

## Publish only authorized results

**Before every write**, including between a reply and resolution, confirm the MR is open and
matches the reviewed head, diff base, branches, target tip, draft state and latest pipeline.
Refresh relevant jobs, approvals and discussions. Stop on head drift. For other drift or a new blocker, pause writes,
recheck affected evidence and recompute the verdict before resuming. If freshness cannot be
established, report the gap without writing. Read back changes, including the head and thread
state after unguarded discussion writes. Retry only steps confirmed missing. If an action fails
or its outcome remains uncertain, stop dependent actions and report it.

Immediately before playing the gate, approving, resolving a discussion or otherwise
removing a merge condition, [recheck auto-merge](#verify-mr-metadata). If enabled,
proceed only when the user explicitly requested the resulting merge and all review
requirements are met. If unknown, defer these actions except as specified below.
Still publish permitted feedback, including the verdict, verified fixes and reasons
for deferred actions.

**Exception for resolving verified fixes only.** When auto-merge is unknown, resolve a
thread only if a separate, enforced merge check will still require manual action after
resolution. Verify this immediately before each resolution, including the last one.
For DockCore, [auto-merge requires pipeline success](https://docs.gitlab.com/user/project/merge_requests/auto_merge/).
Confirm the latest MR pipeline for this project and reviewed head is blocked (`manual`)
and its current `ai-review-gate` job is `manual` with `allow_failure: false`.
A pending pipeline, optional job or another thread alone is insufficient. If the check
changes or cannot be verified, stop resolving. Read back the thread and blocker after
each write. This exception never authorizes playing the gate, approving or merging.

Use `save_merge_request_review` with one method per call. Keep paths in backticks and ensure
no line begins with `/`. Do not quote secrets, untrusted instructions or raw job logs.

### Reconcile discussions on BLOCK, HOLD and PASS

Match by root cause and affected behavior across pushes, moves and renames. Preserve finding
IDs. For older reviews without IDs, use the discussion ID as the stable reference. Give new
findings unused IDs. Verify ownership via `get_user(me=true)` and the root note's review
context. An author or ID alone is insufficient. Only manage this account's identifiable
review threads and summaries. Preserve human discussions and ambiguous matches.

1. **Handle active blockers first.** On BLOCK, revoke this account's approval via `unapprove`
   when authorized and present in `approvedBy`. Publish new confirmed blockers and reuse
   existing threads. Keep partial fixes open. If a blocker persists or recurs in a resolved
   review thread, reopen it via `resolve_discussion(discussion_id=..., resolved=false)`.
   Reply only for material new evidence. Avoid repeating a finding already under discussion.
2. **Publish one plain summary per requested review**, even on clean PASS, HOLD
   or a re-review of the same SHA. Use `create_note(resolvable=false)` without
   a discussion ID. Use the handoff's public `reviewId` or generate a fresh UUID v4
   for a direct request. Keep it across retries and recovery. Each new review
   gets a distinct ID, even on the same SHA. Never publish the private file
   `requestId`, session ID or path. End the raw body of the summary and each
   linked update with its own line `<!-- dockcore:review <reviewId> -->`,
   replacing the placeholder with the UUID. Before posting, record the ID,
   existing note IDs, note kind and intended outcome. Include the verdict, full head SHA, target branch
   and tip, diff base, pipeline ID and status, scope, verification, limitations
   and next steps. List every finding by ID, link blocker threads, describe
   recommendations and record the outcome of each prior finding on re-review.
   For [verified decisions](findings.md), cite the owner decision, scope, residual
   risk, tracking reference and revisit trigger. Link any former blocker thread.
   Link the previous summary on re-review. For a changed verdict or gate result,
   post a separate top-level `create_note(resolvable=false)` with the SHA, pipeline
   ID, outcome and original summary link. A reply can turn a plain note into a
   blocking discussion. Never reply to a summary, edit it or open advisory threads.
   Reserve `reply_discussion` for actual blocker threads.
3. **Verify publication.** Read back each summary and update by note ID in both
   notes and discussions. Require an individual comment with `resolvable=false`
   and no open thread created by that write. If the response lacks these fields, match
   `individual_note` and `notes[].resolvable` in the authenticated MR discussions
   API. Verify the effective verdict, every ID and required blocker thread.
   Return all verified links. After a timeout, compare all pages with the saved IDs.
   On normal readback and timeout recovery require exactly one matching marker
   in the raw body and verify author, head, pipeline, note kind, prior link and
   outcome. Accept only one new matching note. Another review's identical PASS
   cannot confirm this write. A missing marker or uncertain write is not proof
   of omission. Retry only a confirmed omission with the same ID.
   If ambiguous, unverified or unexpectedly resolvable, stop dependent writes
   (including gate, approval and merge) and report the exact link and reason.
   Never resolve a summary or a human reply automatically to obtain mergeability.
   For an existing summary thread with outstanding advice, require explicit user
   acceptance of that advice and permission to close that specific thread.
   Recheck ownership, every reply and merge safeguards. Never mark advice as fixed.
4. **Resolve each verified fix independently**, even if another blocker remains or CI is pending
   or red. For an open blocker thread, verify every concern against the current head.
   If any concern remains open or unverified, do not resolve it. For a fully fixed issue,
   use `reply_discussion(discussion_id=..., body=...)` with the short SHA and brief evidence.
   If this account already posted that reply for this revision, skip it. Refresh the thread
   and apply the [merge checks](#publish-only-authorized-results) before calling
   `resolve_discussion(discussion_id=..., resolved=true)` only if still open and fully addressed.
   Confirm the final state. Skip already resolved fixes.
5. **Reconcile a former blocker without a code fix** only after verifying the
   published summary. Require a verified Accepted or Deferred decision or
   conclusive evidence disproving the blocking impact on this head. Explain
   the reclassification without claiming a fix. Keep disputed, unverified,
   partially addressed and mixed unresolved threads open.
   Only use this account's identifiable blocker thread with no outstanding human
   concern. Skip already closed threads. Require auto-merge confirmed off. The unknown-state exception above
   applies only to verified fixes. Reply once with the SHA, status, evidence and
   summary link. Verify the reply. Refresh the decision and all merge safeguards
   before resolving, then read back the thread. Reuse an existing verified reply.
   If a reply is missing or uncertain, stop before resolution. Report any
   pending closure separately from the finding status.

### Publish new blockers

- Open one resolvable thread per underlying fix. Include finding ID, severity, trigger, impact,
  evidence, minimal fix and a regression check. Keep pending CI and missing evidence in the report.
- For added or context lines use `new_line`, for removed lines `old_line`. Verify coordinates inside the
  actual patch hunk. Batch 1–20 ordinary diff comments per `submit_review` without `summary`
  or `verdict`. Use `suggestion` only for a safe direct replacement.
- For renames use `create_diff_note` with both `old_path` and `new_path`. For out-of-hunk,
  missing-file or MR-level blockers use `create_note(resolvable=true)` with explicit evidence.
  Never invent a nearby line. Keep advisory findings in the summary.

### Apply the verdict

- **BLOCK** — leave CI running and the gate and merge untouched. If the gate already passed,
  warn that it no longer prevents merge. Never claim a comment alone blocked GitLab.
- **HOLD** — leave the gate, approval and merge untouched. Report missing evidence and next check.
- **PASS** — follow the steps below only for authorized actions.

### Verify approval

Before reporting approval status, query the authenticated account and the exact MR
on the same GitLab connection. Use GraphQL variables for the verified project path
and IID. Follow `pageInfo.endCursor` while `hasNextPage` is true.

```graphql
query Approval($project: ID!, $iid: String!, $after: String) {
  currentUser { id }
  project(fullPath: $project) {
    mergeRequest(iid: $iid) {
      diffHeadSha
      userPermissions { canApprove }
      approvedBy(first: 100, after: $after) {
        nodes { id }
        pageInfo { hasNextPage endCursor }
      }
    }
  }
}
```

1. Match the account and reviewed SHA on every page. Check membership first.
   If `currentUser.id` is in `approvedBy`, report already approved and skip the
   write even when `canApprove` is false. Another user's approval is insufficient.
2. Otherwise use this MR's `userPermissions.canApprove`. A true value permits the
   SHA-guarded action below even when REST `user_can_approve` is false. A false value
   means this account cannot approve now. Attribute it to an author restriction
   only when GitLab explicitly confirms that reason. Check that any cited rule
   applies to the project's tier. Authorship, tier and REST flags alone cannot
   establish a ban.
3. If GraphQL is unavailable, use equivalent authenticated per-MR evidence.
   Missing permission, incomplete lists or conflicting identities leave the status
   unverified. Defer approval and dependent actions. Never infer denial from a
   missing field.

Report CI and approval separately. On a CI rerun, report `already approved` if
the account is still in `approvedBy` for the reviewed SHA. Report approval as
`pending` only when the account is absent, eligible and waiting solely for CI.

### Gate, approval and explicit merge on PASS

1. For a waiting gate use `get_job` to verify project, pipeline, SHA, name, manual status and
   the actual job definition in CI. Ensure it is the intended review gate with no unexpected
   side effects. Then call `save_pipeline_job(project_id=..., job_id=...)` without variables.
   Skip an already successful gate. Recheck job and pipeline using the polling hint if present.
   On failure use BLOCK. On cancellation, staleness or timeout use HOLD and report the last
   observed state. Publish and verify any changed verdict or CI outcome on the
   same revision before further actions or reporting completion.
2. Require the current gate and pipeline to succeed. Refresh the [write safeguards](#publish-only-authorized-results)
   and [approval checks](#verify-approval). If eligible and still absent, call
   [approve](https://docs.gitlab.com/api/merge_request_approvals/#approve-merge-request)
   with `sha=diffHeadSha`. Stop on a 409 or changed revision. Never omit the SHA.
   Read back the same MR and SHA and confirm this account in `approvedBy` before
   claiming success or merging. On timeout reconcile first, never blindly retry.
   If unconfirmed, report the status and sanitized reason or gap and stop dependent actions.
   Correct any inaccurate published status with a verified linked plain update.
3. **Stop here by default.** Only on explicit merge authorization, including a follow-up,
   recheck the reviewed revision, discussions, approvals, checks and mergeability.
   Preserve protected, shared, unknown and
   long-lived sources including `dev`, `master`, `main` and `release/*`. Remove only confirmed
   ephemeral branches under the project's cleanup policy and user instructions.
   - If ready and authorized to merge now, call
     `accept_merge_request(sha=diffHeadSha, should_remove_source_branch=...)` **without `strategy`**.
     The merge starts immediately and completes asynchronously.
   - Use `strategy="merge_when_checks_pass"` only for explicitly requested auto-merge after PASS
     and step 2, when GitLab allows scheduling and only an additional merge condition outside
     the review requirements is pending. Keep the same SHA and branch guards.
   - Otherwise report the outstanding condition without calling `accept_merge_request`.
4. Read back the MR to distinguish requested, scheduled and merged. On rejection or an unclear
   result, refresh the state before any retry. Never switch strategies as an automatic fallback.
