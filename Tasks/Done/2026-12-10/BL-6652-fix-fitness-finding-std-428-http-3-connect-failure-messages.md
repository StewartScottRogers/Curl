---
id: BL-6652
title: Fix fitness finding STD-428: HTTP/3 connect-failure messages differ from curl 8.23.0
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Wire/Quic/Curl.Quic.UnitLibrary/QuicHandshakeFailures.cs, Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs, Wire/Quic/Curl.Quic.UnitTests/FitnessStd428Tests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6652 â€” Fix fitness finding STD-428: HTTP/3 connect-failure messages differ from curl 8.23.0

## Goal

STD-428 from the outside fitness review of 2026-12-10T1200 no longer reproduces: HTTP/3 connect-failure messages differ from curl 8.23.0. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `STD-428`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, winget curl 8.18.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed · **Area:** HTTP/3, QUIC TLS · **Platforms:** Windows, Linux
- **Server:** the aioquic mock, and `caddy:2.11.9-alpine` reached by IP (no SNI).
- **Repro, expected (curl 8.23.0) and actual:**
  - (a) `curl -sSk -m 10 --http3-only --curves secp521r1 https://127.0.0.1:<p>/`: curl `curl: (7) Failed to connect to 127.0.0.1:<p> after N ms: Could not connect to server`; port `curl: (7) The server closed the QUIC connection with TLS alert HandshakeFailure (ClientHello has no supported key share).`
  - (b) `--curves bogus123` and (c) `--tls13-ciphers TLS_BOGUS` (with `--http3-only`): curl `curl: (59) Failed to connect to 127.0.0.1:<p> after N ms: Could not use specified SSL cipher`; port `failed setting curves list: 'bogus123'` and `failed setting TLS 1.3 cipher suite: TLS_BOGUS` (these match 8.18 and the TCP path, not 8.23.0's QUIC path).
  - (d) a server that closes with TLS alert InternalError (Caddy by IP): curl `Could not connect to server`; port `The server closed the QUIC connection with TLS alert InternalError.`
  - (e) `--http3 --tls-max 1.2` to a UDP-only port: curl `(35) ... Could not connect to server`; port `(35) ... SSL connect error`.
- **Likely location:** `Wire/Quic/Curl.Quic.UnitLibrary/QuicHandshakeFailures.cs`, and `Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs` (`CurvesListRefused`, ~line 1068) when the dial is QUIC.
- **Acceptance check:** (a)–(e) print curl 8.23.0's text with the same exit codes.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] (a)–(e) print curl 8.23.0's text with the same exit codes.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Wire/Quic/Curl.Quic.UnitTests/FitnessStd428Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: a QUIC connect failed in the handshake printed the server's own wording (or OpenSSL's cipher/curves text, or "SSL connect error") as the final error, where curl 8.23.0's QUIC filter ends with "Failed to connect to H:P after N ms: <words>". Fix: QuicHandshakeFailures.FromServerClose sets EndsWithFailedToConnect for handshake closes ((a), (d): exit 7, Could not connect to server); QuicDialer routes refused --ciphers/--tls13-ciphers/--curves through the same line (exit 59, "Could not use specified SSL cipher", (b), (c)), and --tls-max below 1.3 keeps exit 35 with new QuicHandshakeFailure.ClosingWords = "Could not connect to server" (e). TlsFailureMessages.cs untouched. Tests: Wire/Quic/Curl.Quic.UnitTests/FitnessStd428Tests.cs, plus updated TcpConnectorQuic/FitnessStd385 tests in Networking.UnitTests. Not re-measured against real 8.23.0 here; text pinned as the finding quotes it.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 1799a601 1660c53b 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. HTTP/3 connect failures end with curl 8.23.0's Failed to connect line
