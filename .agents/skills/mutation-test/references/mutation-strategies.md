# Design a realistic mutation

Start with the behavior the change implements or tests. Read the relevant
contract, ADR, actual caller and consuming code. If they disagree, surface the
decision instead of silently turning the current implementation into a requirement.

Pick a plausible maintenance mistake with a consequence a caller can observe.
Prefer the highest-impact case the existing tests appear least able to distinguish.
For a fix, consider restoring the original failure on the current test suite.
For a tests-only change, challenge the production behavior the tests claim to protect.

| Risk | Example edit | Distinguishing observation |
|---|---|---|
| Wire format | Omit a required field with a default. | Compare emitted JSON to a fixture before decoding. |
| Local diagnostics | Serialize a confirmation mismatch. | Look for the local input even under a different key. |
| Route equality | Compare query keys alone. | Change one value. Check inequality in both directions. |
| Client isolation | Load an uncached image through the API client. | Check which client received the request. |
| Cancellation | Map nested cancellation to a network failure. | Check that cancellation reaches the caller. |

Trace a concrete input through dispatch, guards, state and the final assertion.
Look for another test that already protects the behavior. Check whether the
fixture, mock or round trip hides the wrong result. Distinguish invalid inputs
with a specified rejection from unreachable states. Skip cosmetic changes
unless the text or formatting is itself contractual.

Return to [verification](../SKILL.md#verify-a-candidate). After a confirmed gap,
describe how a new test would fail on the mutation and pass on the original.
If a test experiment is in scope, verify that pair separately and preserve
the initial result for the unchanged suite.
