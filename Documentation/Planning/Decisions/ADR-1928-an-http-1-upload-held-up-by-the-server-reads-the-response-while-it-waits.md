# ADR-1928 — An HTTP/1.x upload held up by the server reads the response while it waits

- **Status:** Accepted
- **Date:** 2026-12-24

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7361. Extends ADR-0688.

## Context

A server that answers early often stops reading the request. A body sent without waiting for `100 Continue` was then
written with nothing reading the response, so once the socket's buffers were full Curl waited for as long as the
server kept the connection open. Measured with curl 8.24.0 on Linux and Windows over plain HTTP, and on Linux over
TLS 1.2 and TLS 1.3 (BL-7361 Notes): curl delivers a 413 and exits 0, ends with exit 52 at a close and with exit 56 at
a fatal alert or a record that does not decrypt, each within a second of the server's answer. It also delivers a 413
that a reset follows, on both platforms, where Curl failed with exit 55.

`HttpContinueWaitConnection` already does this for a body that waited for `100 Continue`, by reading the status line
from the moment the head is out.

## Decision

- Every HTTP/1.x body sent without that wait goes out through `HttpEarlyResponseConnection`, bodies of bytes too.
- The response is read only once a write does not complete at once. A write that the socket takes at once starts no
  read, so an upload the server keeps up with is sent as before.
- The connection's first write is never raced: a TLS handshake deferred to it (`--tls-earlydata`) has to end first.
- A status of 300 or above, the connection's end or a TLS failure cancels the write and cuts the body short. Interim
  replies are read past, and once the body is sent they reach the response's reader before a final one arrives.
  `CURLOPT_KEEP_SENDING_ON_ERROR` lets the body go on past the status.
- After a failed write the status line is read: a refusal is delivered instead of the exit 55 of the reset behind it.
  With no refusal the failure stays exit 55 (ADR-0040).
- A body of bytes is written in the pieces curl's upload buffer holds, so that what was sent is known when it is cut
  short. `--trace` then shows those pieces, as curl's does.

## Consequences

- A 2xx response still waits for the whole body to be sent, where curl reads both at once: BL-7363.
- HTTP/2 and HTTP/3 streams are unchanged; BL-7362 has the HTTP/2 case.
- A held-up upload keeps one read of the connection pending while it writes, as ADR-0730 avoided. TLS streams allow
  one read beside one write, and BL-7302 and BL-7325 made the hand-built ones answer while a write is held up.

## Amendment, 2026-12-25 (BL-7363): the response is delivered while the upload goes on

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"). Measured with curl 8.24.0 over plain HTTP/1.1 on Linux and
Windows (BL-7363 Notes): curl reads and writes in one loop. A response that does not stop the upload is delivered while the body is held up. One
that closes its connection then ends the transfer and gives the rest of the body up; after any other the rest is still sent. A server that
sends the body back as it reads it works with curl, where Curl and the server waited for each other.

- A `100 Continue` no longer ends the search for a status. Once the wait for it is over, `HttpContinueWaitConnection` hands what it has read, and
  every further read, to an `HttpEarlyResponseConnection`, so a body with `Expect` and one without are sent the same way.
- When a line arrives that is neither a refusal nor a `101` while a write is held up, the handler reads and delivers the response, and the upload goes
  on as a task beside it (`HttpUploadDuringResponse`).
- A body still held for `100 Continue` when a 2xx arrives is sent beside that response from the start, once the wait runs out.
- The two take turns (`HttpUploadTurns`): only one runs at a time, and it gives the turn up only while it waits for the network, the body's source or the
  clock. Neither the event sinks nor the writer's counts are then used by two threads at once, and the lines come out in an order one loop could give.
- The upload has ended, sent or cancelled, before the exchange gives its outcome, also when the exchange fails or its time runs out.
- A body that cannot be read any further, as a file that shrinks, ends the transfer at once with exit 26, also while more of the response is awaited (measured).
- A write that fails after such a response, or while it is still to be read, delivers it and is then exit 55, unless the response closes the connection, as after an early 2xx (BL-4909).
- A reset that ends a held-up upload with no response is reported by the read, not the write: exit 56 on Windows, and off Windows exit 52, as the end of the connection. This
  replaces the exit 55 above for connections without TLS. Over TLS it is not measured, and the exit 55 stays there (BL-7384). A write that fails at once
  keeps its exit 55 too (ADR-0040).

Rejected: running both sides at once with locks around what they share. The order of their lines would then depend on the scheduler.

## Amendment, 2026-12-26 (BL-7384): the read tells of every reset, and what was sent is reported

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"). Measured with curl 8.24.0 on Linux and Windows, over plain HTTP/1.1 and TLS
1.2 and 1.3 (BL-7384 Notes).

- After any failed write past the first, held up or not and with TLS or without, the response is read first, as curl reads before it writes. A reset that
  no response precedes is therefore the read's: exit 56 over TLS and on Windows, exit 52 for a plain connection off Windows. This replaces the exit 55 the
  last point above kept for TLS and for a write that fails at once, and the one the first decision kept when there is no refusal.
- A write that fails at once after a 2xx that keeps the connection delivers that response and is then exit 55, as a held-up one does.
- When the server ends the connection before the whole body has gone out, `abort upload after having sent N bytes` comes before the failure's own line,
  also when the connection ends during the wait for `100 Continue`. A reset that is exit 56 has no such line.
- A send failure with a socket's error, and a body shorter than it said, are `-v` lines too, as curl's `failf` makes them.
- A file is read synchronously, as curl's `fread` is. .NET otherwise moves the read to another thread, the read counts as pending, and the
  head goes out alone (ADR-0688), which let a close right after the head arrive before any of the body was sent.

## Amendment, 2026-12-26 (BL-7410): a resend ends the upload before the body is rewound

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"). Measured with libcurl 8.24.0 on Linux and Windows (BL-7410 Notes): a `401`
that is answered with a resend gives up the rest of the held-up upload and closes the connection, with and without `CURLOPT_KEEP_SENDING_ON_ERROR`. Curl
does the same: what is still being sent, or read from the body's source, has ended before the body is rewound.

## Amendment, 2026-12-27 (BL-7418, BL-7413): a 1xx head is written when it arrives, and when the response is read stays as it is

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"). Measured with curl 8.24.0 over plain HTTP/1.1 on Linux and Windows (the
tasks' Notes).

- A 1xx head that arrives while a write, or a read of the body that is raced against the response, is held up is read and written at once, by the upload in
  its own turn. This replaces "interim replies are read past, and once the body is sent they reach the response's reader" of the first decision. One that
  arrives while the socket takes every write waits for the next write held up or for the end of the body.
- The reader of a `100 Continue` that ends the wait takes nothing of what follows it. A 413 in the same segment was lost to the search for a status, and the
  upload then waited until `-m`, where curl delivers the 413.
- The response is still read only once a write does not complete at once. Reading it from the second write on was tried for a server that answers and resets
  at once on Windows (BL-7413) and rejected: the native build delivers such a response as often as curl does without it, and only a build that is compiled as
  it runs loses the race more often.

## Amendment, 2026-12-27 (BL-7435): the response is also read while the rate or the body's source holds the upload

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"). Measured with curl 8.24.0 over plain HTTP/1.1 on Linux and Windows (the
task's Notes).

- While `--limit-rate` holds the next piece back, the response is read as it is while a write is held up, and it stops the upload, or is delivered beside it, in the
  same cases. The wait is still one timer on the injected `TimeProvider`: an answer ends it at once, and nothing polls.
- A read of the body's source that is not over yet is raced against the response after a wait for `100 Continue` too, and a response that does not stop the upload
  is handed over to its reader then, not once the source gives more.
- A reset met during either wait is the read's failure, exit 56, on every platform. The exit 52 off Windows of the amendments above is for a reset met while a
  piece is written.

## Amendment, 2026-12-27 (BL-7438, BL-7433): the last bytes of a challenged upload are sent, and an ended response waits for no source

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"). Measured with curl 8.24.0 over plain HTTP/1.1 on Linux and Windows (the
tasks' Notes).

- A 401 or 407 that arrives with fewer than 2000 bytes of a body of known length left does not stop the upload at its status line: its head is read beside the
  upload, as a 200's is. If a second request answers it and the connection stays open, the rest is sent, the body is rewound after that, and the
  connection is used again. If not, the rest is given up as soon as the head is read. This narrows the amendment for BL-7410.
- What is left is counted in whole writes: one still held up counts as unsent, where curl counts the bytes the socket took.
- What a chunked source gave after the wait for `100 Continue` is sent before the source is waited for again. It was held back for the next read, so the server
  did not see it.
- A read of the source that cannot be cancelled, as standard input's, is left behind when the response ends the upload or the server ends the connection. curl does this for
  `-T .` on Windows. Elsewhere, and for `-T -`, curl is blocked in that read; Curl ends without waiting for input it would not send.

## Amendment, 2026-12-28 (BL-7527): an unanswered end does not end the wait for `-T -`

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"). ADR-2021 replaces the last sentence above for a server that ends the connection
without an answer: Curl then waits for the pipe, as curl does, and fails in the write, exit 55. A response still ends the wait at once.
