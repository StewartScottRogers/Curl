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
completed: 2026-12-22
---
# BL-7068 — Run the certificate-check extensions on WebTransport, DNS over QUIC and coaps connections

## Goal

`--mldsa-verify`, `--require-sct` and `--dane` check the server's certificate, or refuse the transfer, on every QUIC and DTLS connection an extension opens.

## Context

Security. Found by the review of BL-6982 (ADR-1682) and confirmed in the code: `CertificateCheckingTlsProvider.VerifyServerCertificateChain` returns the inner verdict without calling a hook, and WebTransport, DNS over QUIC and `coaps://` verify only through that method. A `webtransport` URL with `--require-sct` against a trusted certificate with no SCT connects without a word. `CertificateCheckHooksTests` pins the pass-through (about line 274) and must change.

## Acceptance criteria

- [x] Tests show each of the three routes ends with exit 60 (or a refusal naming the option) when an active check fails, and still connects when it passes.
- [x] Without an active check, the three routes behave as before.
- [x] ADR-1682 states every route the checks cover.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Cause: `CertificateCheckingTlsProvider.VerifyServerCertificateChain` passed curl's verdict on without asking a check, and a
  handshake an extension runs itself asks nothing else. It now refuses (exit 60, naming the options) under an active check, and those
  handshakes run the checks through `HandshakeCertificateChecks` before they send anything (ADR-1695).
- A fourth caller the task did not name in its text, the `--dns-over-quic` resolver, had the same hole and is covered; a refusal there is
  exit 6, as an untrusted certificate there already was.
- `CertificateChecksOnExtensionHandshakesTests` runs the real `--mldsa-verify`, `--require-sct` and `--dane` through the console's
  composition. With the checks switched off in `HandshakeCertificateChecks`, its six refusal cases fail and its three passing cases pass.
- `Measure-CodeQuality.ps1 -SkipTestRun` over fresh coverage: 0 failing members in the eight changed production assemblies.
- Not measured against real curl: these options and schemes are extensions curl does not have.
- Not covered, for follow-up tasks: the TCP TLS connections to a `--dns-over-tls`, Oblivious DoH or `--doh-url` resolver.

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 79283f9a 09c9787e 294b75fc c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51099543565 (40e81d530a) passed build, fast tests and quality on Windows and the build and tests on Linux. GitHub had no macOS runner, so macOS is not yet run.
