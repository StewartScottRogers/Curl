---
id: BL-6716
title: Fix Surly report 2026-12-10T2315 #1: --ws-extended-connect h2 on wss:// offers no ALPN, so TLS servers cannot pick h2 and the transfer exits 16
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/WebSocketExtendedConnect/Curl.Extension.WebSocketExtendedConnect.UnitLibrary]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6716 — Fix Surly report 2026-12-10T2315 #1: --ws-extended-connect h2 on wss:// offers no ALPN, so TLS servers cannot pick h2 and the transfer exits 16

## Goal

On `wss://`, `--ws-extended-connect h2` offers ALPN `h2` in the ClientHello, the server selects it, and the WebSocket opens by extended CONNECT (RFC 8441), as ADR-1111 says. `--http2 https://` already offers `h2,http/1.1`.

## Context

Reported by the Surly book: Z:\repos\Surly\Documentation\Bug-Reports\2026-12-10T2315-Curl-bug-report.md (Surly commit 6cea0004), against Curl v0.4.0-preview.17 (Windows, Schannel). Surly-reported fixes get the next numbered preview tag once they reach a green master (CLAUDE.md, Git and GitHub). This is an extension: test it against its specification and ADR, not against curl.

Repro: `curl -sk --ws-extended-connect h2 wss://127.0.0.1:47991/chat -d hi -m 5` against a TLS server that logs the offered ALPN: observed `client offered ALPN []`, exit 16. Expected: ALPN `[h2]` offered, h2 selected, WebSocket opened.

## Acceptance criteria

- [x] A TLS server sees ALPN `h2` offered by `--ws-extended-connect h2` on `wss://`, and the WebSocket opens (exit 0) against an RFC 8441 server.
- [x] A server that negotiates anything else still fails with exit 16, as ADR-1111 says.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the behaviour; platform-neutral.
- [x] `Curl.Conformance.Extended.UnitTests` passes, and changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Root cause: the hook asked for `ApplicationProtocols = ["h2"]`, but `TcpConnector.ApplicationProtocolsFor` offers a target's own ALPN list only when `PoolScheme` is `https` (wss has none), so it returned an empty list. The secure h2 target now carries `PoolScheme = "https"` and `IsNeverPooled`, as the gRPC extension does (ADR-1197). No new ADR. A non-h2 negotiation still exits 16 (existing test). Unit tests pin the target on wss/ws/h3.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 5c672cbe 787c7aff c71ddfbb 13ce3af2 efc6e1b7.
- 2026-12-10: Doing -> Done. Secure h2 target now carries PoolScheme https so the ClientHello offers ALPN h2; unit tests and gates pass.
