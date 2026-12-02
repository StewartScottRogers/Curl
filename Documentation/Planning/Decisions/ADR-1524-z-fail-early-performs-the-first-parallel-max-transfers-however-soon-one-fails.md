# ADR-1524: `-Z --fail-early` performs the first `--parallel-max` transfers however soon one fails

- Status: Accepted
- Date: 2026-11-29
- Task: BL-6180
- Decided by Claude under Stewart's delegation

## Context

curl 8.22.0 adds every transfer within `--parallel-max` to its multi handle before it performs any. Curl
starts them one after another, so a first transfer that failed at once was recorded before the later ones had
started, and they were skipped with its code (ADR-1515, decision 2). Measured by BL-6175 on 2026-11-29 (curl
8.22.0, Schannel, Windows), with `127.0.0.1:1` refusing at once:
`curl -Z --fail-early -sS -m 5 -w 'n=%{urlnum} e=%{exitcode}\n' http://127.0.0.1:1/0 http://127.0.0.1:1/1 <silent listener>/2 <silent listener>/3 http://127.0.0.2:1/4`
prints `n=0 e=7`, `n=1 e=7`, `n=2 e=42`, `n=3 e=42`, `n=4 e=7` (its own connect failure).

## Decision

1. After a failure under `--fail-early`, Curl still starts each of the first `--parallel-max` transfers. Each
   then ends as any other: with its own result, or aborted with 42 by the abort a second later (ADR-1517).
   One that has to wait for another host's first connection is aborted with 42 without being performed, as
   before (ADR-1515, decision 3).
2. Only the transfer past `--parallel-max` is skipped with the first failure's code (ADR-1515, decision 1).
3. A fatal failure without `--fail-early` is unchanged: it was not measured here.

This replaces ADR-1515, decision 2.

## Consequences

Which transfers are performed no longer depends on how fast the first one fails.
