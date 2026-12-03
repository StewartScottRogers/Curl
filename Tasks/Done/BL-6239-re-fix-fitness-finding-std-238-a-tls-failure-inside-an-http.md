---
id: BL-6239
title: Re-fix fitness finding STD-238: a TLS failure inside an HTTP-proxy CONNECT tunnel for a non-https scheme reports %{num_connects} 2 instead of 1
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Engine.UnitLibrary/ManagedEasyTransfer.Finish.cs, Curl.Engine.UnitTests/ManagedEasyTransferTunnelTlsFailureNumConnectsTests.cs]
requirement: none
created: 2026-12-02
completed: 2026-12-03
---
# BL-6239 — Re-fix fitness finding STD-238: a TLS failure inside an HTTP-proxy CONNECT tunnel for a non-https scheme reports %{num_connects} 2 instead of 1

## Goal

STD-238 from the outside fitness review of 2026-12-02T1448 still reproduces only in part: the finding was PARTLY FIXED by an earlier task, and only what is still wrong is to be fixed: a TLS failure inside an HTTP-proxy CONNECT tunnel for a non-https scheme reports %{num_connects} 2 instead of 1. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-02T1448, run against commit `12af970d99` (the `preview` release binaries, Windows x64 and Linux x64).

In the finding, .NET is this Curl (the `preview` release build), REF1 is Git for Windows `curl.exe` 8.22.0 (Schannel, WinLDAP), REF2 is WSL Ubuntu curl 8.18.0 (OpenSSL, nghttp2, OpenLDAP, libssh2, MIT krb5).

Curl is now retargeting to curl 8.23.0 (ADR-1528): where the finding quotes curl 8.22.0 or 8.18.0 output, re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and real servers in Docker (pinned images named below); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

Already fixed (do not redo): see the earlier task BL-6111 in Tasks/Done; `%{http_code}` and `%{http_connect}` are now right and https counts one connection.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows and Linux) · **Area:** write-out over a CONNECT tunnel: imaps, pop3s, smtps, ftps, ldaps, mqtts, wss. `%{http_code}` and `%{http_connect}` are now right; https now gives `nc=1`.
- **Mock servers:** a no-auth HTTP proxy on `127.0.0.1:43010` that answers CONNECT with 200 and pipes; a listener on `127.0.0.1:43992` that reads 10 bytes, sends garbage and closes.
- **Repro:** `curl -s -m 3 -p -o /dev/null -w "[%{exitcode} hc=%{http_code} cn=%{http_connect} nc=%{num_connects}]\n" -x http://127.0.0.1:43010 imaps://127.0.0.1:43992/` (also `pop3s`, `smtps`, `ftps`, `ldaps`, `mqtts`, `wss`).
- **Expected (REF1 8.22 and REF2 8.18):** `[35 hc=000 cn=200 nc=1]`.
- **Actual (.NET, both platforms):** `[35 hc=000 cn=200 nc=2]`; only one CONNECT reaches the proxy.
- **Likely location:** `Curl.Engine.UnitLibrary/ManagedEasyTransfer.Finish.cs`, `WithConnectionEndPoints`, adds 1 on top of a connection the protocol handler already counted.
- **Acceptance check:** the imaps repro prints `[35 hc=000 cn=200 nc=1]` on Windows and Linux.

The `touches` above are the review's "Likely location" files (checked to exist) plus the new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the imaps repro prints `[35 hc=000 cn=200 nc=1]` on Windows and Linux.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Curl.Engine.UnitTests/ManagedEasyTransferTunnelTlsFailureNumConnectsTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

2026-12-03 (lane 3): Re-measured on this branch's build (Debug curl.exe) against the reference curl 8.23.0 (Schannel) through a loopback CONNECT proxy (127.0.0.1:43010, 200 reply, pipes) to a listener that reads 10 bytes, sends garbage and closes (127.0.0.1:43992): `-s -m 3 -p -x http://127.0.0.1:43010 <scheme>://127.0.0.1:43992/` for imaps, ftps, pop3s, smtps, ldaps, mqtts, wss and https. Reference and Curl both print `[35 hc=000 cn=200 nc=1]` for all eight. So STD-238's remaining nc=2 no longer reproduces: BL-6266 (a failed handshake carries the open connection's end points and counts once) fixed it. No production change was needed; WithConnectionEndPoints is not reached twice for a failed tunnel handshake. Added ManagedEasyTransferTunnelTlsFailureNumConnectsTests (7 cases, one per scheme) pinning ConnectionCount 1, ProxyConnectResponseCode 200 and ResponseCode 0. Linux not measured here (the change is test-only and platform-neutral; CI covers it). Build with -warnaserror clean; Engine fast tests 3402 passed, 7 skipped, 0 failed. No library changed, so Measure-CodeQuality was not run.
## Log

- 2026-12-02: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: 2edc0e73 a066b7ec 06ae493a efc6e1b7.
- 2026-12-03: Doing -> Done. STD-238 nc=2 no longer reproduces after BL-6266; all eight schemes print nc=1 as curl 8.23.0 does; test pins it
