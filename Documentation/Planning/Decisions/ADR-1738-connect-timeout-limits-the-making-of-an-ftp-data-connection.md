# ADR-1738 — `--connect-timeout` limits the making of an FTP data connection, as curl 8.24.0 does

- **Status:** Accepted
- **Date:** 2026-12-22

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-7017.
Supersedes the limit ADR-0286 removed; its connector and its exit 28 for a system-timed-out dial stay.

## Context

ADR-0286 followed curl 8.21.0, which did not hold an FTP data connection to `--connect-timeout`.
The target is now curl 8.24.0 (ADR-1641), which does. Measured 2026-12-22 with the official
8.24.0 Windows build and `Record-CurlExchange.ps1 -Ftp`:

- Passive, `PASV` naming 10.9.8.7: exit 28, `Connection timeout after N ms`,
  `Failed to connect to 127.0.0.1:P via 10.9.8.7:258 after N ms: Timeout was reached`,
  `shutting down connection #0`. N counts from the operation's start. It came about one second
  after `--connect-timeout` had run from the dial (2021 ms for 1, 4019 ms for 3).
- Active, `RETR`, `LIST` or `STOR` unanswered, `--connect-timeout 1`: exit 12 after about 1 s,
  with `Accept timeout occurred while waiting server connect`, `Remembering we are in directory "..."`,
  `FTP response timeout`, `control connection looks dead`, `shutting down connection #0` and
  `%{response_code}` 000. Without `--connect-timeout` the same lines come after 120 s.

## Decision

1. The FTP handler cancels a passive dial `--connect-timeout` (300 s when not given) after it
   began, and an active accept after the shorter of the accept timeout and `--connect-timeout`,
   counted from the answered `EPRT` or `PORT`. The connector keeps no limit of its own.
2. The handler ends the passive dial at the limit itself, not one second later: the extra second
   is taken to be how often curl's own loop wakes (inferred, not read from its source).
3. An `EPSV` dial the limit ended does not try `PASV`. Not measured: an `EPSV` dial goes to the
   control connection's host, which the loopback recorder cannot leave unanswered.

## Consequences

- `ftp://` with `--connect-timeout` no longer runs on to the system's connect timeout or to the
  60-second accept timeout.
- The test that pinned curl 8.21.0's behaviour (CGR-101) is gone.

**Amended 2026-12-29 (BL-7635):** once an HTTP proxy has been sent the data connection's CONNECT, curl 8.24.0 (measured
on Windows, `-p -x`) says `Proxy CONNECT aborted due to timeout`, not `Connection timeout after N ms`. Under `PASV` that is
the exit 28 message. After `EPSV` it writes `Failed EPSV attempt. Disabling EPSV`, sends `PASV` and ends at once with
exit 28 `server response timeout`. Curl does the same; decision 3 stands only for a dial that goes through no HTTP proxy.
