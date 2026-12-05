---
id: BL-6412
title: Fix fitness finding EXT-151: `--masque` with HTTP/3: a proxy that refuses or closes is reported as exit 56 "QUIC: recvfrom() … Connection refused", and `-v` shows a connection to the target
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/Masque/Curl.Extension.Masque.UnitLibrary/Tunnel/MasqueDatagramConnector.cs, Extended/Features/Masque/Curl.Extension.Masque.UnitLibrary/Tunnel/MasqueConnectionHook.cs, Extended/Features/Masque/Curl.Extension.Masque.UnitTests/MasqueProxyRefusalExitCodeTests.cs]
requirement: none
created: 2026-12-04
completed:
---
# BL-6412 — Fix fitness finding EXT-151: `--masque` with HTTP/3: a proxy that refuses or closes is reported as exit 56 "QUIC: recvfrom() … Connection refused", and `-v` shows a connection to the target

## Goal

EXT-151 from the outside fitness review of 2026-12-04T2128 no longer reproduces: `--masque` with HTTP/3: a proxy that refuses or closes is reported as exit 56 "QUIC: recvfrom() … Connection refused", and `-v` shows a connection to the target. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-04T2128 (`Documentation/Reviews/Curl-Fitness-Review-2026-12-04T2128.md`, finding `EXT-151`), run against commit `10825506c7` (the ADR-1540 folder-move merge) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528).

In the finding, .NET is this Curl; REF1 is Windows' own `C:\Windows\System32\curl.exe` 8.23.0 unless the finding names another reference (REF2 Git for Windows `curl.exe` 8.22.0, REF3 WSL Ubuntu curl 8.18.0). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Source paths in the finding use the nested layout of ADR-1540. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (3 runs) · **Area:** extension option `--masque`
- **Mock:** a TCP listener on `127.0.0.1:39944` that logs the first bytes it receives and closes without answering.
- **Repro:** `curl -v -k -m 5 --masque "http://127.0.0.1:39944/masque?h={target_host}&p={target_port}" --http3-only https://127.0.0.1:39943/`
- **Expected (port docs, `MasqueDatagramConnector`):** every open failure other than an unreachable proxy is exit 7; TFTP gives `curl: (7) MASQUE proxy closed the connection before answering the connect-udp upgrade`.
- **Actual (.NET):** `* Trying 127.0.0.1:39943...` (the target, not the proxy), then `curl: (56) QUIC: recvfrom() unexpectedly returned -1 (errno=10061; Connection refused)`; the listener shows the upgrade request did reach the proxy.
- **Likely location:** `Extended/Features/Masque/Curl.Extension.Masque.UnitLibrary/Tunnel/MasqueDatagramConnector.cs` and `MasqueConnectionHook.cs`; the QUIC transport's error mapping over `ConnectUdpChannel`.
- **Acceptance check:** the repro exits 7 with the same "MASQUE proxy closed…" message TFTP gives, and `-v` names the proxy.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [ ] the repro exits 7 with the same "MASQUE proxy closed…" message TFTP gives, and `-v` names the proxy.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Features/Masque/Curl.Extension.Masque.UnitTests/MasqueProxyRefusalExitCodeTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `curl --ai-help` stays right for the option whose behaviour changes (BL-911).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-04: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: f8a30672 2c84dc71 06ae493a 1e5edaba efc6e1b7.
