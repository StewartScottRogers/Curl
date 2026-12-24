---
id: BL-7225
title: Check name constraints on the path --dane matches a trust anchor record with
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/Dane/Curl.Extension.Dane.UnitLibrary/Tlsa/ServerCertificateIssuers.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-23
---
# BL-7225 — Check name constraints on the path --dane matches a trust anchor record with

## Goal

`--dane` refuses a trust anchor match through a sub-CA whose name constraints do not permit the server's names, with or without `-k`.

## Context

A server could be wrongly accepted when the certificate `--dane` matched as a trust anchor (TLSA usage 2 or 0) has an issued
sub-CA with name constraints, and that sub-CA signs a certificate for a name it may not certify. ADR-1803's path walk
(`Extended/Features/Dane/Curl.Extension.Dane.UnitLibrary/Tlsa/ServerCertificateIssuers.cs`) checks names, signatures, CA flag,
`keyCertSign`, path length and dates, but not name constraints (RFC 5280 section 4.2.1.10).

- **Who can use it:** the holder of a name-constrained sub-CA below the anchor a site publishes. PKIX verification normally refuses such a
  path. It does not when `-k` turns it off, which is how a private DANE-TA anchor is used (ADR-1128), or when it finds another path,
  for example through a cross-signed copy of the sub-CA without the constraint.
- **Measured** (2026-12-23, Windows, built curl, `openssl s_server` on loopback, a sub-CA permitted only `DNS:other.test`, leaf for
  `ripe.net`): `--cacert ca.pem` exits 60; `-k` alone gives 200; `-k --dane 1.1.1.1` exits 60 because no TLSA record matches. So under
  `-k` the DANE check alone decides.
- **Read, not measured:** that a matching TLSA record then accepts the constrained path. An end-to-end run needs a DNSSEC-signed name whose
  TLSA record names a CA under our control; a unit test on `TlsaCertificateMatcher` can show it.
- **Also decide:** whether certificate policies, unknown critical extensions and an extended key usage that leaves out server
  authentication on an issuer need the same treatment. When unsure, refuse.

## Acceptance criteria

- [x] A TLSA usage 0 or 2 record that matches an anchor reached only through a sub-CA whose name constraints exclude the server's names, or do not permit them, is `NoMatch`; permitted names still match.
- [x] An issuer with a name constraint form Curl does not evaluate, or an unknown critical extension, is left out (fail closed); an ADR amends ADR-1803.
- [x] A focused unit test in `Curl.Extension.Dane.UnitTests` pins each of these; changed libraries stay inside the four quality gates.
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Done by session lane 4 in the commit titled `fix(dane): BL-7225 ...` (ADR-1821, which amends ADR-1803).

- Cause: `ServerCertificateIssuers` never read an issuer's name constraints. It now leaves out an issuer whose constraints do not allow the
  server's names (the connected host and the certificate's DNS and address names), or hold a form other than DNS names and addresses.
- Also decided: an extended key usage without server authentication, and any critical extension not evaluated (policy constraints and
  mappings among them), leave the issuer out too.
- 21 of the first 280 Dane test cases fail with these checks switched off.
- Not run end to end: that needs a DNSSEC-signed name whose TLSA record names a CA under our control. The tests go through
  `TlsaCertificateMatcher.Match` with generated chains.
- Dane tests 285, Composition 90, Conformance.Extended 1,751 passed (1 skipped); the Dane gate has no failing member.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: f757613d 29b18501 54bab415 efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51458264845 passed
