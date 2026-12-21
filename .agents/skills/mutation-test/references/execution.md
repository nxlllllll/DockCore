# Run a mutation experiment

Apply these safeguards to builds, test discovery, engines and independent replays.
Keep the caller's permissions. If a safeguard is unavailable, explain the gap
and limit work to reading reports and tracing code.

## Prepare one private copy

- Pin the requested inputs before copying. For local work include relevant edits
  and untracked inputs. For a review use only the pinned revision. Verify the
  copied paths and contents against that snapshot. Never run untrusted build steps.
- Create an exclusive temporary directory outside all checkouts. Record its resolved
  location and identity. Copy files independently. Reject links or paths that can
  escape the directory. Exclude credentials, Git metadata and old outputs.
  Use trusted tools with no secrets or external side effects. Keep writable caches,
  logs and build outputs private. Leave worktrees, the index and existing artifacts intact.
- Treat baseline, one mutation and restored baseline as one replay. Keep a pristine
  input manifest for comparison. An engine scan and each independent replay get
  separate copies. Never reuse an interrupted copy.

## Bound the work

1. Before launch, record a deadline for the experiment, an aggregate memory limit and
   a minimum host memory reserve. Use current available memory, any tighter host
   limits and evidence from comparable runs. Leave room for the IDE and other work.
   Stay with static analysis if the budget cannot fit while preserving that reserve.
2. Use a trusted execution facility that enforces limits for the entire job,
   including descendants, from the first instruction. Require a way to stop only
   that job on cancellation, deadline or supervisor loss. Attaching to an already
   running process can miss early children. A list of names or parent IDs cannot
   prove ownership. Keep shared daemons and existing workers out of the job.
3. Run one heavy job at a time. Limit engine workers to one by default. Check
   host headroom independently of job usage before each phase and during execution.
   Include setup, builds and child processes in the budget. Wait for the group
   to finish before the next phase, even if its parent has already exited.
4. On cancellation, deadline, memory limit, low host reserve or lost supervision,
   stop launching work and terminate only the verified group. Record the cause
   and mark the interrupted probe `Inconclusive` even if a test also failed.
   Never retry by silently increasing limits, narrowing the suite or disabling
   isolation. Respect a user stop immediately.

## Close the experiment

- After a completed replay, including an expected test failure, restore the
  private inputs. Verify the manifest before rerunning the original selection
  once within the same budget. Skip this rerun on interruption or mismatch.
  Without a passing restored control, the result is `Inconclusive`.
- On every exit confirm that no owned worker remains. If termination is uncertain,
  stop further execution, preserve the directory and report the uncertainty.
  Never kill by executable name or touch an unrelated session.
- Check the original inputs and index for drift. Report unexpected changes without
  reverting them. Reassess any affected evidence before using it.
- Save required evidence separately. Recheck the disposable directory's identity,
  containment and links before removing it. Verify removal. If unsafe or denied,
  leave it in place and report the local path and reason. Never widen the deletion
  scope or reuse that directory.
- Report the probe outcome and cleanup independently. A leftover directory alone
  does not invalidate a completed, verified replay. After an interruption recheck
  ownership and state before cleanup. Never infer ownership from a name alone.
