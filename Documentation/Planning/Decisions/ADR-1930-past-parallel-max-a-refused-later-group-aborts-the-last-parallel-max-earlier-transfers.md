# ADR-1930: Past `--parallel-max`, a refused later group aborts the last `--parallel-max` earlier transfers under `-Z`

- Status: Accepted
- Date: 2026-12-24
- Task: BL-7328
- Decided by Claude under Stewart's delegation.
- Completes ADR-1901 and ADR-1911, which left this case out.

## Context

Measured on curl 8.24.0 (Windows) with `-Z --parallel-max M`, N transfers before a refused `--next` group, N above M.
The refused group is a `-d` with `-I` or `--no-head` conflict, or one with no URL.

| M | N | Performed | Aborted | Requested |
|---|---|-----------|---------|-----------|
| 1 | 2 | 1 | 1 | the first |
| 1 | 3 | 2 | 1 | the first two |
| 2 | 3 | 1 | 2 | the first |
| 2 | 5 | 3 | 2 | the first three, and sometimes the fourth |

The refusal's lines are written, then each aborted transfer gives `curl: (42) Transfer aborted due to critical error
in another transfer` and its `-w` output, and the exit code is 2, also when a performed transfer failed. `-w` shows
`%{http_code}` 000 and a `%{conn_id}` of its own; `%{num_connects}` was 1 in most runs and 0 in some. No `-o` file
is made for an aborted transfer.

## Decision

Curl performs the first N minus M transfers, then writes the refusal and fails the last M as above, with
`%{num_connects}` 1. It sends no request for an aborted transfer. Which transfers are still running when curl reaches
the refused group depends on the servers' timing; this is what it does when they finish in the order they started.

## Consequences

`NextGroupMethodConflictTests` pins it. Where curl has already sent an aborted transfer's request, Curl does not.
