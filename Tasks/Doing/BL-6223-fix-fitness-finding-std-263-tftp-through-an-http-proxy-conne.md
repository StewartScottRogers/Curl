---
id: BL-6223
title: Fix fitness finding STD-263: TFTP through an HTTP proxy (CONNECT-UDP): no -v lines, and the connect-failure message names the proxy's port instead of the target's
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Original.Protocol.Tftp.UnitLibrary/TftpProtocolHandler.cs, Curl.Original.Protocol.Tftp.UnitLibrary/TftpMasqueReply.cs, Curl.Original.Protocol.Tftp.UnitTests/TftpMasqueProxyVerboseTests.cs]
requirement: none
created: 2026-12-02
completed:
---
# BL-6223 — Fix fitness finding STD-263: TFTP through an HTTP proxy (CONNECT-UDP): no -v lines, and the connect-failure message names the proxy's port instead of the target's

## Goal

STD-263 from the outside fitness review of 2026-12-02T1448 no longer reproduces: TFTP through an HTTP proxy (CONNECT-UDP): no -v lines, and the connect-failure message names the proxy's port instead of the target's. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-02T1448, run against commit `12af970d99` (the `preview` release binaries, Windows x64 and Linux x64).

In the finding, .NET is this Curl (the `preview` release build), REF1 is Git for Windows `curl.exe` 8.22.0 (Schannel, WinLDAP), REF2 is WSL Ubuntu curl 8.18.0 (OpenSSL, nghttp2, OpenLDAP, libssh2, MIT krb5).

Curl is now retargeting to curl 8.23.0 (ADR-1528): where the finding quotes curl 8.22.0 or 8.18.0 output, re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and real servers in Docker (pinned images named below); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows 3 runs, Linux 1) · **Area:** TFTP via `-x http://`, both platforms.
- **Servers:** any TFTP server on `127.0.0.1:45069`; nothing listening on `127.0.0.1:45099`; a Python mock on `127.0.0.1:45098` that reads the request headers, answers `HTTP/1.1 403 Forbidden\r\nContent-Length: 0\r\n\r\n` and closes.
- **Repro:**
  - `curl -sS -v -o /dev/null -x http://127.0.0.1:45099 tftp://127.0.0.1:45069/hello.txt`
  - `curl -sS -v -o /dev/null -x http://127.0.0.1:45098 tftp://127.0.0.1:45069/hello.txt`
  - `curl -sS -v -o /dev/null -x http://localhost:45099 tftp://127.0.0.1:45069/hello.txt`
- **Expected (REF1 8.22):**
  - Dead proxy: `* Trying 127.0.0.1:45099...`, `* connect to 127.0.0.1 port 45099 from  port 0 failed: Connection refused`, `* Failed to connect to 127.0.0.1:45069 over proxy 127.0.0.1 after 0 ms: …`, `* closing connection #0`, then `curl: (7) Failed to connect to 127.0.0.1:45069 over proxy 127.0.0.1 after 0 ms: Could not connect to server`. With `localhost`, also the resolve lines and both Trying attempts.
  - 403 proxy: 17 `-v` lines, including `* CONNECT-UDP: no ALPN negotiated`, `* Establishing HTTP proxy UDP tunnel to 127.0.0.1:45069`, the `> GET …/.well-known/masque/udp/127.0.0.1/45069/` request headers, `< HTTP/1.1 403 Forbidden` and `* CONNECT-UDP tunnel failed, response 403`.
- **Actual (.NET):** only the final stderr line. Dead proxy: `curl: (7) Failed to connect to 127.0.0.1:45099 over proxy 127.0.0.1 after 1 ms: …` (the proxy's port); with `localhost`: `…to localhost:45099 over proxy localhost…`. 403 proxy: only `curl: (7) CONNECT-UDP tunnel failed, response 403`. Exit codes and the bytes sent to the proxy match.
- **Likely location:** `Curl.Original.Protocol.Tftp.UnitLibrary/TftpProtocolHandler.cs`, `FailThroughHttpProxyAsync` (~line 297): returns `connected.ErrorMessage` unchanged and passes no transfer events into the proxy connect, the request write or `TftpMasqueReply.ReadAsync`.
- **Acceptance check:** the three repros give REF's stderr apart from `ms` values; the first ends with `Failed to connect to 127.0.0.1:45069 over proxy 127.0.0.1 …`; the second prints 17 lines.

The `touches` above are the review's "Likely location" files (checked to exist) plus the new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [ ] the three repros give REF's stderr apart from `ms` values; the first ends with `Failed to connect to 127.0.0.1:45069 over proxy 127.0.0.1 …`; the second prints 17 lines.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Curl.Original.Protocol.Tftp.UnitTests/TftpMasqueProxyVerboseTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: e5bc1b63 a3dae680 06ae493a efc6e1b7.
