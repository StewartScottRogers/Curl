# ADR-2031: An --ssh-jump close waits only briefly for the jump host

- Status: Accepted
- Date: 2026-12-28
- Decided by Claude under Stewart's delegation
- Task: BL-7552

## Context

Closing a jump connection sent `CHANNEL_EOF` and `CHANNEL_CLOSE` and waited without limit for the server's
`CHANNEL_CLOSE`. Behind a relay that went silent after the body, Curl had a whole HTTP download and had not exited
115 s later; with `-m 10` it exited 28. curl 8.24.0 has no `--ssh-jump`; a program using a real tunnel ends when
the response ends. For `sftp://` and `scp://` themselves curl waits for the server's close too (measured the same way),
so those sessions are not changed.

## Decision

The wait is 1 s when something was read after the last write, and 10 s when written bytes are unanswered, which the
jump host may still be passing on to the target (an FTP upload's data connection).

## Consequences

A silent jump host costs a finished download at most 1 s. `-m` expiring inside that second still gives exit 28.
