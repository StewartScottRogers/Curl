---
id: BL-7068
title: Run the certificate-check extensions on WebTransport, DNS over QUIC and coaps connections
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/Certificates/CertificateCheckingTlsProvider.cs, Extended/Protocols/WebTransport/Curl.Extended.Protocol.WebTransport.UnitLibrary/Session/TlsProviderCertificateVerifier.cs, Extended/Protocols/DnsQuery/Curl.Extended.Protocol.DnsQuery.UnitLibrary/Transport/Quic/DnsQuicCertificateVerifier.cs, Extended/Features/EncryptedDns/Curl.Extension.EncryptedDns.UnitLibrary/DnsOverQuic/TlsProviderCertificateVerifier.cs, Extended/Protocols/Coap/Curl.Extended.Protocol.Coap.UnitLibrary/Dtls/Handshake/DtlsClientHandshake.cs]
requirement: none
created: 2026-12-22
completed:
---
# BL-7068 — Run the certificate-check extensions on WebTransport, DNS over QUIC and coaps connections

## Goal

`--mldsa-verify`, `--require-sct` and `--dane` check the server's certificate, or refuse the transfer, on every QUIC and DTLS connection an extension opens.

## Context

Security. Found by the review of BL-6982 (ADR-1682) and confirmed in the code: `CertificateCheckingTlsProvider.VerifyServerCertificateChain` returns the inner verdict without calling a hook, and WebTransport, DNS over QUIC and `coaps://` verify only through that method. A `webtransport` URL with `--require-sct` against a trusted certificate with no SCT connects without a word. `CertificateCheckHooksTests` pins the pass-through (about line 274) and must change.

## Acceptance criteria

- [ ] Tests show each of the three routes ends with exit 60 (or a refusal naming the option) when an active check fails, and still connects when it passes.
- [ ] Without an active check, the three routes behave as before.
- [ ] ADR-1682 states every route the checks cover.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 79283f9a 09c9787e 294b75fc c271975f efc6e1b7.
