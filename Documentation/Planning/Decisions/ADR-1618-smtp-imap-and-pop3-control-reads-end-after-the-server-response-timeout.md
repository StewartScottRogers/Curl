# ADR-1618 — SMTP, IMAP and POP3 control reads end after the server response timeout

- Status: Accepted
- Date: 2026-12-10
- Task: BL-6696
- Decided by Claude under Stewart's delegation.

## Context

STD-439: a mail server that stops answering made Curl wait forever, where curl exits 28 with `server response timeout` after 60 seconds (libcurl's pingpong timeout, `PINGPONG_TIMEOUT_MS`), keeping the last complete reply's code as the response code. FTP already had the timeout (`FtpSession.ReadReplyWithinServerResponseTimeoutAsync`); SMTP, IMAP and POP3 had none.

## Decision

- `ServerResponseRead.ReadAsync` in `Curl.Protocol.Abstractions` reads a control connection once with a deadline on the transfer's `TimeProvider`, and throws `ServerResponseTimeoutException` (exit 28, `server response timeout`) when no byte arrives in time. The SMTP, IMAP and POP3 control channels read every reply line through it, with `ITransferContext.FtpServerResponseTimeout` (60 seconds, or `--ftp-response-timeout`) as the limit.
- The deadline is per read: a server that keeps sending bytes is never cut off, and an IMAP literal streamed to the output is not bounded (it is body transfer, not a reply). The timeout ends the session with no `QUIT` or `LOGOUT`, as curl does.
- Not done here: the finding's side note that curl ignores `-Y`/`-y` while waiting for the end-of-data reply; the speed limit is untouched by this change.

## Consequences

One shared helper keeps three protocols identical and is tested once. A cancelled transfer (`-m`) is still reported as its own timeout, never as this one.
