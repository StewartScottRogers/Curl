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
completed:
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

- [ ] the repro prints `curl: (56) Recv failure: Connection was reset`.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Curl.Networking.UnitTests/HttpProxyTunnelResetAfterJunkTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-02: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: b954d971 ac1c5f8d 06ae493a efc6e1b7.
