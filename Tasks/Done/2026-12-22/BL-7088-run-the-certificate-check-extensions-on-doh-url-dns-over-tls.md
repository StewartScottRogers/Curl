---
id: BL-7088
title: Run the certificate-check extensions on --doh-url, --dns-over-tls and Oblivious DoH resolver connections
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/CurlComposition.cs, Extended/Features/EncryptedDns/Curl.Extension.EncryptedDns.UnitLibrary, Extended/Features/ObliviousDoh/Curl.Extension.ObliviousDoh.UnitLibrary]
requirement: none
created: 2026-12-22
completed: 2026-12-22
---
# BL-7088 — Run the certificate-check extensions on --doh-url, --dns-over-tls and Oblivious DoH resolver connections

## Goal

`--mldsa-verify`, `--require-sct` and `--dane` check resolver TLS connections too, or the option help says they do not.

## Context

Reported by the lane that fixed BL-7068 (c958e37ba8, ADR-1695), which covered `--dns-over-quic`: the TLS connections of these three resolvers skip the checks. Decide per check whether it makes sense for a resolver (DANE needs a DNS answer first, so it may not) and record it.

## Acceptance criteria

- [x] A test through the console's production composition pins, for each of the three resolvers, that a failing check stops the lookup, or that the help states the exception.
- [x] A refusal names the option, for `--dns-over-quic` too.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- 2026-12-22: Not started. Design from BL-6991's lane, by reading only. ADR-1703 is reserved for it.
  - Which checks: all three fit. `--dane` looks its TLSA records up through its own named resolver, so it cannot recurse, and it lets an IP address host stand.
  - `--dns-over-tls`: `ResolverHooks.CheckedBy` already lends `ResolverHookServices.CertificateChecks`. In `DnsOverTlsResolverHook`, wrap the `TcpConnector` with `ConnectorOver` and the TLS provider with `TlsProviderOver`, both from the same hooks, or the check does not learn the port.
  - Oblivious DoH: wrap the connector in `ObliviousDohResolverHook` with `ConnectorOver`.
  - `--doh-url`: wrap what `EngineComposition.CreateDohConnector` returns, in `CreateDnsResolver`, `DialingResolverOf` and `CurlComposition.DialingDohResolverOf`, through a function passed in like `EngineExtensionHooks.CertificateCheckingConnectorOver`.
  - Trap: `KeptDohResolver` (Curl.Api, libcurl) keeps a DoH resolver by its network and TLS options alone. A resolver kept from a transfer without a check would then serve one with a check, unchecked, so the checks must be part of that key.
  - Naming the option: refusal texts such as `DANE: no TLSA record of ...` do not name it, and a resolver drops the text. `Curl.Networking` need not change: `CertificateCheckingConnector` already wraps the transfer's connector whenever a check is active, so it can collect a refusal made during its own connect and append ` (--dane: <refusal>)` to the failure's message. A `tftp://` or other datagram transfer does not go through it and needs the same.

- 2026-12-22: Done in the session lane, commit 4a53af5d35, ADR-1703. Cause: each of the three resolvers built its own connector, which no check wrapped.
  All three checks now judge all three resolvers; none needed an exception.
  - `CurlResolverCertificateCheckIntegrationTests` runs `--mldsa-verify` through the production composition for each resolver.
    Its five rows were seen failing with the wiring taken out: exit 6 without the option's name.
  - For `--dns-over-quic` the naming rests on the shared code (`CertificateCheckHooks.FirstRefusalAsync`) and its unit tests; no test
    runs a QUIC resolver through the whole composition to read the message.
  - `Curl.Api` did not limit session resumption under a check; it does now.
  - Follow-up: BL-7106.
- 2026-12-22: CI run 51183685704 (d16bf36f1a): Build and test passed on Windows and Linux, and Quality gates (windows-latest) passed. macOS had not run yet.

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: aa2d3bc5 9221c113 c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. Fixed and pushed; CI run 51183685704 (d16bf36f1a) passed the build, fast tests and quality gates on Windows and the build and fast tests on Linux.
