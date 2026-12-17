# ADR-1646 — FTP and FTPS send no QUIT when they close the control connection, as curl 8.24.0

- Status: Accepted
- Date: 2026-12-16
- Task: BL-6760
- Amends: ADR-0050, ADR-0468
- Decided by Claude under Stewart's delegation.

## Context

curl 8.24.0 (upstream commit 8dc5f0cde7 "ftp: stop sending QUIT", curl/curl #23725) removed the
`FTP_QUIT` state, `ftp_block_statemach` and `ftp_quit` from `lib/ftp.c`. `ftp_disconnect` now only marks
the connection shut down and the socket closes; about 239 `tests/data` files lost the final `QUIT` from
their `<protocol>` part. The follow-up commit dcf07dec47 "ftp: handle STOP in ftp_pp_statemachine" does not
bring it back. SMTP, IMAP and POP3 still send `QUIT` or `LOGOUT`. BL-6747 re-vendored the 8.24.0 test data
and made the conformance harness ignore a final `QUIT` line of an FTP case, which hid the change.

## Decision

- `Curl.Original.Protocol.Ftp` sends no `QUIT` on any path: after a success, after a failure that curl's
  `ftp_done` leaves "alive fine", under a wildcard, with `-Z`, on FTPS, and when the connection cache closes
  a kept control connection. A session ends by handing the control connection to the cache, or by closing it.
- `FtpKeptConnection.ShutDownAsync` sends nothing and reads nothing; the 120-second wait for `QUIT`'s reply,
  `QuitsOnShutDown` and `FtpControlChannel.StopReporting` (whose only job was to hide `QUIT` and its reply
  from `-v`, `--trace` and `-D`) are gone, as is the `TimeProvider` the kept connection held.
- The harness no longer strips a `QUIT` line from the `<protocol>` of an FTP case
  (`UpstreamCaseVerification.FtpQuitStrips`): FTP cases compare exactly. The cases that still name `QUIT`
  (with `<strip>`) are unaffected.
- SMTP, IMAP and POP3 are unchanged.

## Consequences

Every FTP unit test asserts the control bytes without `QUIT`. A server that waited for `QUIT` sees the
connection close instead, exactly what curl 8.24.0 does. This amends ADR-0050 and ADR-0468, which had the
kept connection send `QUIT` from `ShutDownAsync`.
