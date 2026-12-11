---
id: BL-6594
title: Fix fitness finding STD-370 remainder: plain -k (SslStream route) reports record version 0x0909 as SEC_E_INVALID_TOKEN; curl 8.23.0 reports SEC_E_INVALID_PARAMETER
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs, Transfer/Networking/Curl.Networking.UnitLibrary/SslStreamTlsProvider.cs, Transfer/Networking/Curl.Networking.UnitTests/FitnessStd370SslStreamTests.cs]
requirement: none
created: 2026-12-09
completed: 2026-12-09
---
# BL-6594 — Fix fitness finding STD-370 remainder: plain -k (SslStream route) reports record version 0x0909 as SEC_E_INVALID_TOKEN; curl 8.23.0 reports SEC_E_INVALID_PARAMETER

## Goal

The plain `-k` (SslStream) route on the Windows build reports a server record with version 0x0909 (any TLS content type with a major version of 3 or more and a truncated ServerHello) as `curl: (35) schannel: next InitializeSecurityContext failed: SEC_E_INVALID_PARAMETER (0x8009035d) - One or more of the parameters passed to the function was invalid.`, as System32 curl 8.23.0 does.

## Context

Remainder of fitness finding STD-370 (outside fitness review 2026-12-08T2149). BL-6557 fixed every row on the hand-built `--cacert` route and measured System32 curl 8.23.0: a major version of 3 or more gives SEC_E_INVALID_PARAMETER (0x0909, 0x0400, 0x800B, 0xFF03); major 0 to 2 gives SEC_E_INVALID_TOKEN. On the SslStream route Curl still prints SEC_E_INVALID_TOKEN for 0x0909, because SslStream's exception does not carry the record version: the route needs to see the first server record's header (for example by observing the bytes in the transport stream under the SslStream) to classify the failure. Read BL-6557's Notes in `Tasks/Done` first.

Mock: a PowerShell loopback server that reads the ClientHello, sends the hex bytes `16090900040200000000` and closes. Repro: `curl -sS -o NUL -k https://localhost:<p>/`.

## Acceptance criteria

- [x] `-k` against the 0x0909 mock prints the SEC_E_INVALID_PARAMETER line above and exits 35 on Windows; a record with major version 0 to 2 still prints SEC_E_INVALID_TOKEN.
- [x] A focused unit test in `Transfer/Networking/Curl.Networking.UnitTests/FitnessStd370SslStreamTests.cs` pins it (Windows-only behaviour under `[OSCondition]`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: SslStream's exception for a malformed first record never carries the record version, so the SslStream route could only say SEC_E_INVALID_TOKEN. Fix: ConnectionStream remembers the first two bytes read (FirstRecordVersionAboveTls: content type 20 to 23, major version above 3); after a failed handshake SslStreamTlsProvider.NameRecordVersion wraps a malformed-frame failure in ServerRecordVersionAboveTlsException, which TlsFailureMessages.SchannelSslConnectError prints as SEC_E_INVALID_PARAMETER. Same rule as the hand-built route (BL-6557). Tests: FitnessStd370SslStreamTests (end-to-end rows Windows-only; header, wrapper and message tests everywhere). Not verified: no live run against the real curl.exe binary or a PowerShell mock server; the end-to-end rows use an in-memory server. No ADR needed (reserved ADR-1584 unused).

## Log

- 2026-12-09: Created.
- 2026-12-09: Backlog -> Doing. Criteria at claim: ff7b26e6 87f9dc0e efc6e1b7.
- 2026-12-09: Doing -> Done. SslStream route reports a TLS record version above 3 as SEC_E_INVALID_PARAMETER
