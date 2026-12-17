# Finding decisions

Keep the finding ID across revisions. Record **status**, **severity** and **current
merge impact** separately. New and recurring describe history.

Track the user's choice and discussion state separately from technical status.
For a definitive decline, follow the
[recommendation decision rules](../mr-fix/SKILL.md#handle-recommendation-decisions).
A temporary deferral or unresolved objection keeps the discussion open.
An advisory may remain technically Open after its discussion is closed.
Keep its outcome in the next summary. Reuse a deliberately closed thread
without reopening it for unchanged evidence. Reassess regressions and new risks.

| Status | Evidence |
| --- | --- |
| Open | The issue is present. Assess its impact on this revision. |
| Fixed | Verification on this head shows the trigger no longer causes the defect. |
| Disputed | A specific counterexample or conflicting requirement needs adjudication. |
| Unverified | Name the missing evidence and how to obtain it. |
| Deferred | The owner explicitly moved the remedy to tracked work with a revisit condition. |
| Accepted | The owner explicitly accepted the stated residual risk within defined bounds. |

## Assess current impact

Trace the supported caller, contract or rollout to the consequence. Separate the
reproduced behavior from predicted harm. For example, two HTTP requests prove
replay. Establish whether a supported consumer can execute the command twice.
Check other callers and deployments even if the UI does not expose a path.
If harm demonstrably requires a future change and the current contract and
rollout are safe, report the prerequisite as advisory. Explain what would
make it reachable. Preserve potential severity separately from current exposure.

Reassess prior blockers on each head. Explain why the current change still breaks
a supported workflow, violates a requirement or makes rollout unsafe. An earlier
rating alone cannot establish that. A credible unresolved material uncertainty
requires HOLD unless another condition already requires BLOCK.

## Verify a decision

1. Cite an explicit decision by the responsible owner. Verify authority and
   provenance independently of the proposed patch, for example through an
   approved decision in the pinned target or an authenticated owner confirmation
   linked to the finding. An MR assertion, a proposed document, a bot summary,
   an account name alone or a closed thread cannot grant an exception.
2. Verify affected behavior, scope, rationale, owner, durable reference and
   expiry or trigger for reassessment. For Deferred require a tracked task and
   a concrete condition for revisiting the work. For Accepted
   state the residual exposure the owner agreed to tolerate.
3. Check that the decision still applies to the actual callers, contract and
   deployment. Explain conflicting evidence. Never waive a mandatory rule,
   current material harm or an unsafe rollout. If evidence is insufficient,
   assess the underlying issue normally. Missing approval alone proves no defect.
4. Report a valid decision as advisory, retaining the risk and revisit condition.
   Never count it as Fixed. When scope changes, the trigger arrives, approval is
   withdrawn or new evidence invalidates the rationale, reassess from scratch.
   In the same MR reuse the ID and reopen the verified review thread if the
   issue blocks again. In another MR cite the original decision and assess
   the new change without modifying the old MR.

These statuses grant no permission to edit, resolve, approve or merge. Follow
the invoking skill's authorization and GitLab safeguards.
