---
id: BL-6808
title: --connect-timeout expiring while connecting prints "Connection timeout after N ms", as curl 8.24.0
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpTransferMessages.cs]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6808 — --connect-timeout expiring while connecting prints "Connection timeout after N ms", as curl 8.24.0

## Goal

When `--connect-timeout` expires while connecting, the message is `Connection timeout after N ms`; when only `-m` expires it stays `Connection timed out after N milliseconds`.

## Context

Filed by BL-6785 (ADR-1641 step 3). Measured 2026-12-16 against 192.0.2.1: `--connect-timeout 1` gives `curl: (28) Connection timeout after 1020 ms` in curl 8.24.0 (`lib/cf-ip-happy.c`) and `Connection timed out after 1127 milliseconds` in Curl; with `-m 1` both print `Connection timed out after N milliseconds`; with both options the `--connect-timeout` text wins. The same through `-x socks5://` and `-x http://`. Exit 28 in both. See `HttpTransferMessages.cs` line 815 and the other connectors (`TcpConnector`).

## Acceptance criteria

- [x] The three rows above print the measured texts (N varies).
- [x] Focused unit tests in the libraries that print the text (Curl.Original.Protocol.Http.UnitTests, Curl.Networking.UnitTests).
- [x] `dotnet build` is clean, `dotnet test --filter "TestCategory!=Integration"` is green and `Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates.

## Notes

Connectors (TcpConnector, QuicDialer) now print `Connection timeout after N ms` when --connect-timeout ends a connect; `TcpConnector.IsConnectLimitMaxTime` (set by EngineComposition when a smaller -m is the connect limit) keeps the old text. HttpTransferDeadline picks by whether its own connect timer fired. Resolving text and the -m watchdog text unchanged. Message is the same on every platform/TLS backend (lib/cf-ip-happy.c). No ratchet case identified. Quality measured with Measure-CodeQuality for Networking, Http and Engine libraries: 0 failing members.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 266f4c8a eca4fe79 5f6ca825.
- 2026-12-16: Doing -> Done. --connect-timeout ending a connect prints Connection timeout after N ms, as curl 8.24.0; -m keeps the old text
