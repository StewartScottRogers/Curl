# ADR-1519: `-Z --fail-early` reports aborted transfers as they end

- Status: Accepted
- Date: 2026-11-29
- Task: BL-6175
- Decided by Claude under Stewart's delegation

## Context

Curl left every aborted transfer's report to the end of a `-Z --fail-early` run, in command-line order
(ADR-0127, decision 4, measured on curl 8.21.0), so a connecting transfer that failed later was reported
first. curl 8.22.0 (Schannel, Windows), measured 2026-11-29 with refusing ports (`127.0.0.1:1` refuses at
once, `127.0.0.2:1` after 2 s) and loopback listeners that never reply, writes these `-w` and `curl: (N)`
lines (`A` aborted with 42, `7` own result, numbers are `%{urlnum}`):

| Transfers (`0` first) | Report order |
| --- | --- |
| refused, connecting, silent | 0:7, 2:A, 1:7 |
| silent, silent, refused, silent, silent | 2:7, 0:A, 1:A, 3:A, 4:A |
| silent, refused, connecting, silent | 1:7, 0:A, 3:A, 2:7 |
| `--parallel-max 2`: refused, connecting, silent, silent | 0:7, 1:7, 2:7 (never added) |
| `--parallel-max 3`: refused, silent, connecting, silent | 0:7, 1:A, 2:7, 3:7 (never added) |
| `--parallel-max 2`: silent, refused, silent | 1:7, 0:A, 2:7 (never added) |
| refused, refused at the same host, silent | 0:7, 1:7, 2:A |

So aborted transfers are reported when they are aborted, in the order curl added them among those aborted
together; a connecting one is reported when it ends; the one set up and never added comes last.

## Decision

1. `ParallelRun` holds an aborted transfer's report until the abort has come and no transfer it reaches is
   still running, then writes the held ones in command-line order. A transfer still connecting is not waited
   for. This keeps the order fixed however the cancelled transfers happen to finish.
2. A transfer ending with its own result after the abort has any held aborted reports written first.
3. A transfer cancelled while it waited to start (at the first failure, before the abort) is held until the
   abort, as curl aborts it with the others.
4. Reports of transfers not started after the failure, and of `--skip-existing` transfers, are still left for
   the end of the run (ADR-1515), after every aborted report.

This amends ADR-0127, decision 4, for aborted transfers.

## Consequences

The abort delay and which transfers it reaches are unchanged (ADR-1517).
