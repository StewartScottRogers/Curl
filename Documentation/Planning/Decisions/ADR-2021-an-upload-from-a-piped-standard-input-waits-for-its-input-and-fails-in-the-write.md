# ADR-2021: An upload from a piped standard input waits for its input and then fails in the write

- Status: Accepted
- Date: 2026-12-28
- Task: BL-7527 (settles BL-7448 too)
- Decided by Claude under Stewart's delegation. Amends ADR-1928.

## Context

Under `-T -`, curl 8.24.0 blocks in its read of standard input, so it cannot see that the server has ended the connection until it writes again. ADR-1928
let Curl end without waiting for input it would not send, so it met the end in its read: exit 52 on a new connection, and on a kept-alive one a resend that
ends with exit 65. Measured on Linux and Windows with a pipe that gives a piece, waits and gives another (BL-7527 Notes):

| Connection | curl, `-T -` | curl, `-T .` |
|---|---|---|
| New, dead while the pipe waits | exit 55 `Send failure: ...` | exit 52, or 56 after a reset on Windows |
| Kept alive, dead while the pipe waits | exit 55, no retry | exit 65 |

The bytes counted are those of the pieces sent before. When the pipe gives nothing before the connection's end, the request head and the first piece go
out together, and curl then meets the end in its read as for `-T .`.

## Decision

- `IRewindableUpload.BlocksWhileRead` says that a source's reads block the whole transfer. A piped standard input under `-T -` says so, and off Windows also
  one under `-T .` with `-m` (BL-7448): curl 8.24.0 then waits for the input itself until the time is up, and gives the `-T -` results of the table. The
  table's `-T .` column was measured without `-m`.
- The first read of such a source is over before the request head goes out.
- When the server ends the connection without an answer while Curl waits for such a source, the upload goes on with the next piece, or with the end of the
  body, and the failure of that write is the transfer's: exit 55, not tried again.
- An answer still ends the wait at once, as ADR-1928 decided: curl reads it late, after input it does not send, and the result is the same.

## Consequences

- No piped data is lost silently: the transfer fails, with exit 55 or 65, whenever a part of the pipe was read and not delivered. curl on Windows sends the
  rest of the pipe as if it were all; that stays a recorded defect (`Documentation/Known-Upstream-Curl-Defects.md`).
- A transfer whose server has gone waits for its input as curl's does, until `-m` if the input never comes.

## Amendment, 2026-12-28 (BL-7549): the words when `-m` ends the wait

Decided by Claude under Stewart's delegation. Off Windows curl 8.24.0's read of standard input gives up itself when `-m` passes: exit 28 `Timeout was reached`,
and `-v` `operation aborted by callback`, for `-T -` and `-T .`. `IRewindableUpload.WaitsInReadThatMaxTimeAborts` tells the HTTP handler so. On Windows, and
when the time passes anywhere else, the message stays `Operation timed out after N milliseconds ...`. Only HTTP was measured.
