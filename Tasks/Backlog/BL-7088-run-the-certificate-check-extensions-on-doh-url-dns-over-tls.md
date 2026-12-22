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
completed:
---
# BL-7088 — Run the certificate-check extensions on --doh-url, --dns-over-tls and Oblivious DoH resolver connections

## Goal

`--mldsa-verify`, `--require-sct` and `--dane` check resolver TLS connections too, or the option help says they do not.

## Context

Reported by the lane that fixed BL-7068 (c958e37ba8, ADR-1695), which covered `--dns-over-quic`: the TLS connections of these three resolvers skip the checks. Decide per check whether it makes sense for a resolver (DANE needs a DNS answer first, so it may not) and record it.

## Acceptance criteria

- [ ] A test through the console's production composition pins, for each of the three resolvers, that a failing check stops the lookup, or that the help states the exception.
- [ ] A refusal names the option, for `--dns-over-quic` too.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-22: Created.
