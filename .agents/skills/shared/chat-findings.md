# Findings in chat

Use the same short section for every blocker and recommendation, including
advice on PASS. Group blockers first, then recommendations and prior outcomes.
Preserve IDs and statuses across revisions. Mark new or recurring findings.
Use the user's language for prose and keep severity codes and identifiers.

```text
### <ID> [<severity>] <status> · <short title>
[`<path>:<line>`](<source-link>)
<Trigger, problem and observed consequence or possible harm.>
```

Link the exact line in the recipient's workspace if the file matches the
reviewed content. Otherwise link the GitLab file at the verified SHA and line.
For removed lines use the verified old revision. If no line applies, cite
the verified file or scope without inventing a location.

Use one section per ID. Omit tables, proposed fixes, test instructions and
thread links. Keep coverage, CI and actions separate. Preserve evidence and
discussion links in GitLab and the handoff data.

When discussing a specific fix in `mr-fix`, expand only the selected IDs
with options, trade-offs, the recommended change and verification. Keep
other findings compact. A request to explain a finding grants no edit permission.
