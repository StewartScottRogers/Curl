---
id: BL-6380
title: Fix fitness finding EXT-150: with `--masque`, HTTP/3 transfers resolve the target name locally and send the proxy an IP address (TFTP sends the name)
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/Masque/Curl.Extension.Masque.UnitLibrary/Tunnel/MasqueDatagramConnector.cs, Extended/Features/Masque/Curl.Extension.Masque.UnitLibrary/Tunnel/MasqueConnectionHook.cs, Extended/Features/Masque/Curl.Extension.Masque.UnitTests/MasqueSendsTargetNameTests.cs]
requirement: none
created: 2026-12-04
completed: 2026-12-05
---
# BL-6380 — Fix fitness finding EXT-150: with `--masque`, HTTP/3 transfers resolve the target name locally and send the proxy an IP address (TFTP sends the name)

## Goal

EXT-150 from the outside fitness review of 2026-12-04T2128 no longer reproduces: with `--masque`, HTTP/3 transfers resolve the target name locally and send the proxy an IP address (TFTP sends the name). Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-04T2128 (`Documentation/Reviews/Curl-Fitness-Review-2026-12-04T2128.md`, finding `EXT-150`), run against commit `10825506c7` (the ADR-1540 folder-move merge) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528).

In the finding, .NET is this Curl; REF1 is Windows' own `C:\Windows\System32\curl.exe` 8.23.0 unless the finding names another reference (REF2 Git for Windows `curl.exe` 8.22.0, REF3 WSL Ubuntu curl 8.18.0). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Source paths in the finding use the nested layout of ADR-1540. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium (the local resolver sees every visited host name, defeating the privacy proxy) · **Confidence:** Confirmed (2 runs) · **Area:** extension option `--masque` (CONNECT-UDP)
- **Mock:** a TCP listener on `127.0.0.1:39944` that logs the first bytes it receives (the MASQUE upgrade request).
- **Repro:**
  ```
  curl -sS -k -m 5 --masque "http://127.0.0.1:39944/masque?h={target_host}&p={target_port}" --http3-only https://localhost:39943/
  curl -sS -k -m 5 --masque "http://127.0.0.1:39944/masque?h={target_host}&p={target_port}" tftp://localhost:39943/file
  curl -v -k -m 5 --masque "http://127.0.0.1:39944/masque?h={target_host}&p={target_port}" --http3-only https://example.invalid.r6test/
  ```
- **Expected:** the help says UDP is proxied "so QUIC and HTTP/3 run through it"; RFC 9298 allows `target_host` to be a DNS name the proxy resolves, and the port's TFTP path already sends the name. HTTP/3 should send the name and not resolve it locally.
- **Actual (.NET):** HTTP/3 sends `GET …?h=%3A%3A1&p=39943` then `?h=127.0.0.1&p=39943` (it resolved `localhost` itself); a name that does not resolve locally fails with `curl: (6) Could not resolve host` before the proxy is contacted; TFTP sends `?h=localhost`.
- **Likely location:** `Extended/Features/Masque/Curl.Extension.Masque.UnitLibrary/Tunnel/MasqueDatagramConnector.cs` and `MasqueConnectionHook.cs` (the QUIC path hands over an already-resolved endpoint).
- **Acceptance check:** the first repro logs `?h=localhost&p=39943`, and the `.invalid` repro reaches the proxy listener instead of exiting 6.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the first repro logs `?h=localhost&p=39943`, and the `.invalid` repro reaches the proxy listener instead of exiting 6.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Features/Masque/Curl.Extension.Masque.UnitTests/MasqueSendsTargetNameTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `curl --ai-help` stays right for the option whose behaviour changes (BL-911).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-04: Created.
- 2026-12-04: Backlog -> Doing. Criteria at claim: 522a18ef 221fe62b 06ae493a 1e5edaba efc6e1b7.
- 2026-12-05: Done. QUIC through an `IProxyDatagramConnector` whose `ProxyResolvesHostNames` is true (`--masque` CONNECT-UDP) skips local resolution and hands the proxy the URL's host name; IP literals and CONNECT-IP resolve as before; TLS SNI and the certificate check still use the target name. Tests: `Extended/Features/Masque/Curl.Extension.Masque.UnitTests/MasqueSendsTargetNameTests.cs` and `Transfer/Networking/Curl.Networking.UnitTests/TcpConnectorQuicTests.ProxyResolvedName.cs`. `--masque` is an extension, so no reference curl has it; `--ai-help` lists curl's options only, and the `--extended-help` description now says CONNECT-UDP hands the proxy the name. Repro with a PowerShell loopback listener on 127.0.0.1:39944, built Curl: `--http3-only https://localhost:39943/` sends `GET http://127.0.0.1:39944/masque?h=localhost&p=39943` (was `h=%3A%3A1` then `h=127.0.0.1`), and `https://example.invalid.r6test/` sends `?h=example.invalid.r6test&p=443` (was exit 6 before the proxy). TFTP still sends `?h=localhost`.
- 2026-12-05: Doing -> Done. MASQUE CONNECT-UDP hands the proxy the target name; no local resolution
