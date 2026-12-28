---
id: BL-7432
title: Exit 35 from every TLS protocol for a malformed handshake message once connected on Windows
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TransferTlsRefusal.cs, Transfer/Networking/Curl.Networking.UnitLibrary/SslStreamConnection.cs, Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltTlsConnection.cs, Transfer/Engine/Curl.Engine.UnitLibrary/EndPointReportingProtocolHandler.cs]
requirement: none
created: 2026-12-27
completed: 2026-12-27
---
# BL-7432 — Exit 35 from every TLS protocol for a malformed handshake message once connected on Windows

## Goal

Every protocol over TLS ends with exit 35, as `https` does, when Schannel refuses a handshake message once connected.

## Context

Left over from BL-7414 (ADR-1991). Measured by session lane 6 on 2026-12-26 on Windows 11 with curl 8.24.0's Schannel build and a server on the same computer that sent a malformed NewSessionTicket, or an empty CertificateRequest, before its greeting or right after it.

`imaps`, `pop3s`, `smtps`, `ftps`, `gophers`, `wss` and `mqtts` all give exit 35 and the text `schannel: next InitializeSecurityContext failed: SEC_E_INVALID_TOKEN (0x80090308) - The token supplied to the function is invalid`, or `SEC_E_INVALID_PARAMETER (0x8009035d) - One or more of the parameters passed to the function was invalid.`

`MissingCloseNotifyException.ExitCode` holds the code since BL-7414, and HTTP reports it. These protocols still name `CurlExitCode.RecvError` themselves. FTP also gives `response reading failed (errno: 0)` for a failure on its control connection.

## Acceptance criteria

- [x] Each protocol above ends with curl's exit code and text for both messages, or an ADR says why not.
- [x] A focused unit test in each changed library's own `.UnitTests` project pins it and is platform-neutral.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Fixed in 546b25edfb (ADR-1993). Cause: each protocol named a failed read itself, so that the exit code in `MissingCloseNotifyException` was lost. The engine now names what TLS refused for every scheme but `http` and `https`, so that no protocol library changed.

Measured on 2026-12-27 with curl 8.24.0 on both builds, 60 cases over the seven schemes. Windows: Curl ends with exit 35 and curl's text, or exit 55 when a send meets the message. curl does the same, and which of the two a case gives varies from run to run. Linux: exit 56 as before, and the `ftps` control connection now has curl's text. With `-v`, `ftps` still writes one line more than curl, `response reading failed`.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 2db1bf03 25ac970e c271975f.
- 2026-12-27: Doing -> Done. CI run 52102725360 passed
