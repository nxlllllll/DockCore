# Hand off one MR review

## Orchestrator

Before launching anything, confirm the user explicitly requested this review or
re-review and allows publication in GitLab. Otherwise stop. Never create a
review task from a workflow event or offer a chat-only MR review.

1. Identify the MR by canonical URL or project and IID. Resolve ambiguity first.
   Confirm the open MR and full published head SHA using read-only metadata.
   If unavailable, report the access gap and stop.
   Keep the user's language, review or re-review intent, [mode](../SKILL.md#operating-modes)
   and all scope and permission limits. Never add authorization to merge or auto-merge.
2. Check for an existing handoff for this request. A workflow calling another
   skill still has one orchestrator. Monitor an active handoff instead of starting
   a duplicate. Never reuse a finished session for a new review.
3. Use a supported client facility that can start a separate chat in the same
   project without inherited history, submit a prompt and return the result.
   Never resume, fork, attach the current conversation, or substitute a reviewer
   inside this chat. Keep the client's permissions and credentials intact.
4. Send the [request template](#request-template) once. Never include chat history,
   proposed conclusions, MR text, earlier findings, credentials or implementation details.
5. Confirm launch, tell the user which review started and wait for its result.
   Use the returned session ID to track progress. Surface requests for input.
   A completed session or a green pipeline alone cannot establish a verdict.
6. Match the response to this request, session, project, MR and requested head.
   Read the linked GitLab summary, corrections and findings back independently.
   Missing or inconsistent publication means incomplete review. Report the gap
   and verified links without presenting a chat-only verdict, then stop.
7. Before relaying the verdict, refresh [snapshot metadata](gitlab.md#pin-one-review-snapshot)
   read-only. Compare both branch names and full tips, diff base and the newest
   matching MR pipeline ID and status with the lead's final snapshot. Distinguish
   confirmed pipeline absence from failed reads. A changed target, base, pipeline
   or status makes the result historical even if the source SHA is unchanged.
   For a mismatch or unknown value, identify the drift or gap and withhold current
   clearance. Never start another review without a new explicit request.
8. Report verified results in the original chat with the verdict, findings, CI,
   actual actions, remaining steps and MR links. Never replay the lead's actions
   or infer approval from PASS.

## Request template

Use the same text in every client and for manual paste. Replace only the fields.
Keep the English wording and plain punctuation. Join lines with one space.

```text
Lead this fresh chat using .agents/skills/mr-review/SKILL.md.
The user explicitly requested a <kind> of GitLab project <project> MR <iid> at head <sha>.
<actions>. Report in <language>.
Verify the revision independently. Publish and verify the summary and findings in the MR.
Return the MR URL, both branch names and full SHAs, diff base SHA, latest MR pipeline ID
and status, verdict, findings, verified summary and thread links, CI, gate, actions and next steps.
List evidence gaps. If publication cannot be verified, report an incomplete review.
```

- Use `review` or `re-review`, the verified GitLab target project path (e.g. `nxlllllll/dockcore`),
  numeric IID, full 40-digit hexadecimal head SHA and language name (e.g. `Russian`).
- Default actions are `Use Review and Gate. Do not merge or schedule auto-merge`.
  Preserve every user limit, including narrower permissions. Change merge or
  auto-merge permissions only for the corresponding explicit request.
- Check the entire message including optional fields before sending. Use plain ASCII
  punctuation, no typographic quotes or dashes. Pass it as one data argument or
  native message. Never interpolate it into shell code. If a client cannot carry
  the exact values safely, use the [manual fallback](#manual-fallback).

## Client support

Prefer a native result channel. Check the installed client's capabilities at runtime.

- **Rider Air** — check `air-ide whoami` and `air-ide help sessions`. Verify
  the project directory. Use `air-ide session start --agent <current-agent> --json <prompt>`
  with the prompt as one data argument. Track `session.localSessionId` via
  `air-ide session list --workspace . --json` and match the exact resource.
  The list gives activity only and may be empty even for a live session.
  Arrange the result channel before launch. If the row is missing, keep the
  launch ID and wait on the result channel. Never interpret absence as failure.
- **Other clients** — use an equivalent independent chat with a returned answer
  when supported. For a CLI such as Antigravity, verify that a fresh invocation
  starts a distinct chat with project access and returns its final answer.
  A shared context, a new tab showing the same chat or a tool
  that only prepares a draft cannot provide an independent review.

If the host exposes only session status and both chats can write to shared private
scratch space, reserve a unique private temporary directory outside the checkout.
Only then append this sentence with a fresh request ID and the absolute path
of a new `result.json` in that directory.

```text
Write the sanitized result once as UTF-8 JSON with requestId <id> and all fields above, including the reason if incomplete, to <absolute-path>
```

Never use paths from MR content, overwrite existing files or store transcripts or secrets.
Read only the agreed file as data, check the ID and remove only this handoff's
temporary artifacts after collecting the result.

## Manual fallback

If a clean chat cannot be created, prompted or monitored with a result channel,
tell the user why and ask them to open a new chat in this project. Give the
filled-in review prompt above ready to paste, without scratch instructions.
Stop here. Never offer an in-place review as a fallback.

If launch or completion is uncertain, reconcile the original session first.
Use bounded waits and report stalls. Give the ID if known, last state and missing
evidence. Ask the user to check that session before starting another. Never retry
a potentially active review.
