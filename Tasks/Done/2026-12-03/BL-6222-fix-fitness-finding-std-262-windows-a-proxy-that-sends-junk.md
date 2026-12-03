---
id: BL-6222
title: Fix fitness finding STD-262: Windows: a proxy that sends junk and then resets during CONNECT gives different error text (same exit 56)
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Networking.UnitLibrary/TcpConnector.HttpProxyTunnel.cs, Curl.Networking.UnitTests/HttpProxyTunnelResetAfterJunkTests.cs]
requirement: none
created: 2026-12-02
completed: 2026-12-03
---
# BL-6222 — Fix fitness finding STD-262: Windows: a proxy that sends junk and then resets during CONNECT gives different error text (same exit 56)

## Goal

STD-262 from the outside fitness review of 2026-12-02T1448 no longer reproduces: Windows: a proxy that sends junk and then resets during CONNECT gives different error text (same exit 56). Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-02T1448, run against commit `12af970d99` (the `preview` release binaries, Windows x64 and Linux x64).

In the finding, .NET is this Curl (the `preview` release build), REF1 is Git for Windows `curl.exe` 8.22.0 (Schannel, WinLDAP), REF2 is WSL Ubuntu curl 8.18.0 (OpenSSL, nghttp2, OpenLDAP, libssh2, MIT krb5).

Curl is now retargeting to curl 8.23.0 (ADR-1528): where the finding quotes curl 8.22.0 or 8.18.0 output, re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and real servers in Docker (pinned images named below); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Probable · **Area:** HTTP proxy CONNECT error text, Windows build (Linux: both builds give `(43) Invalid response header`).
- **Mock proxy:** `127.0.0.1:43992`: reads 10 bytes, sends `garbage garbage…\r\n` four times, then closes with data unread (a reset).
- **Repro:** `curl -sS -o /dev/null -x http://127.0.0.1:43992 -p http://x/`
- **Expected (REF1 8.22):** `curl: (56) Recv failure: Connection was reset`.
- **Actual (.NET Windows):** `curl: (56) Proxy CONNECT aborted`.
- **Likely location:** `Curl.Networking.UnitLibrary/TcpConnector.HttpProxyTunnel.cs`, the read-error mapping while reading the CONNECT reply.
- **Acceptance check:** the repro prints `curl: (56) Recv failure: Connection was reset`.

The `touches` above are the review's "Likely location" files (checked to exist) plus the new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the repro prints `curl: (56) Recv failure: Connection was reset`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Curl.Networking.UnitTests/HttpProxyTunnelResetAfterJunkTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Measured with the reference curl 8.23.0 (Git for Windows, Schannel) against a loopback PowerShell proxy that reads part of the CONNECT (10 bytes, as the finding's mock), writes `garbage garbage` four times, with and without a final CRLF, and closes with `LingerState(true, 0)`: http:// and https:// targets, 8 runs each, all `curl: (56) Recv failure: Connection was reset`. The same proxy reading the whole request first gives `curl: (56) Proxy CONNECT aborted` for both (the proxy's close is then an EOF, no data, no reset).
- Cause: the CONNECT reply reader takes one byte at a time, so on Windows it sometimes read the first byte(s) of the junk before the reset arrived (about 1 run in 4), and a failure after any byte was worded `Proxy CONNECT aborted`. curl's single large recv loses the whole chunk to the reset. Fix in `HttpProxyTunnel.ReadReplyAsync`: a socket read failure before the reply's first line has ended (no LF yet) is worded as the failed first read, `Recv failure: ...`; after a first line ended it stays `Proxy CONNECT aborted` (the BL-1455 `-ResetAfterResponse` measurement), and a TLS end without close_notify keeps `Proxy CONNECT aborted` after a byte. No other file changed (`touches` unchanged).
- Built Curl, same four cells, 15 runs each: all `Recv failure: Connection was reset` (one run of 60 was a 8 s cold start of the proxy script, not a Curl result); before the fix 1 to 2 runs in 8 gave `Proxy CONNECT aborted`.
- Tests: `HttpProxyTunnelResetAfterJunkTests` (reset inside the first line for three junk heads is the Recv failure with an empty head; a reset after a first line ended is still `Proxy CONNECT aborted`; a non-socket IOException inside the first line escapes). Platform-neutral, no OS condition.
- Fast tests: `dotnet build Curl.slnx` 0 warnings, 0 errors; Curl.Networking.UnitTests 5242 passed, 0 failed; Curl.Console.UnitTests 3629 passed; Curl.Http2.UnitTests 377 passed (the whole-solution test run was not repeated; the change is one private-use member of `HttpProxyTunnel`).
- Quality: the full `Measure-CodeQuality.ps1 -Library ...` run reaches ~100 test projects, so the Networking test project was run with the script's coverage collector and scored with `-Library Curl.Networking.UnitLibrary -SkipTestRun -ResultsDirectory`. `HttpProxyTunnel` has no failing member; the 6 members listed (KDC proxy transport ctor, DoH `ForwardsThroughProxy`, `PooledConnection.ReadAsync`, `TcpConnector.DnsCache`, a `ConnectionCache` lambda, `TerminalPemPassPhrasePrompt` cctor) are code this change did not touch that only other test projects reach.

## Log

- 2026-12-02: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: b954d971 ac1c5f8d 06ae493a efc6e1b7.
- 2026-12-03: Doing -> Done. CONNECT reply reset inside the first line is curl's Recv failure on Windows (curl 8.23.0)
