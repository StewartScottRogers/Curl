---
id: BL-7242
title: Make --dane check that the certificate names the server for a trust anchor record under -k
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/Dane/Curl.Extension.Dane.UnitLibrary, Extended/Features/Dane/Curl.Extension.Dane.UnitTests]
requirement: none
created: 2026-12-23
completed: 2026-12-23
---
# BL-7242 — Make --dane check that the certificate names the server for a trust anchor record under -k

## Goal

`--dane` with a trust anchor record (TLSA usage 2) refuses a certificate that does not name the server, with or without `-k`.

## Context

RFC 7671 section 5.2 requires a client to check the server's name against the certificate when a usage 2 record matches. `TlsaCertificateMatcher`
does not, and leaves the name to the normal PKIX check, which `-k` turns off. `-k` is how a private DANE-TA anchor is used (ADR-1128). So under
`-k --dane` any certificate below the published anchor is accepted for any host the record covers, such as one another host of the same CA holds.
The name constraint check of BL-7225 (ADR-1821) does not cover this: it only applies when an issuer has constraints.

Read in the code by session lane 4 while working BL-7225, not measured: an end-to-end run needs a DNSSEC-signed name whose TLSA record names a CA
under our control. A unit test on `DaneCheckHook` can show it. Usage 3 must stay without a name check (RFC 7671 section 5.1).

## Acceptance criteria

- [x] A usage 2 record that matches the anchor of a certificate which does not name the server is refused under `-k`; one that names it still matches.
- [x] Usage 3 still matches whatever the certificate names.
- [x] Focused unit tests in `Curl.Extension.Dane.UnitTests` pin both; an ADR amends ADR-1803; changed libraries stay inside the four quality gates.
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- A usage 2 record now matches only when the certificate names the server, with or without `-k`. Usage 0 checks the name as well; usages 1 and 3 are
  unchanged. ADR-1837 records this and amends ADR-1803 and ADR-1821.
- The name check is the base class library's `X509Certificate2.MatchesHostname`. A certificate whose names cannot be read is refused.
- No run with the built curl: it needs a DNSSEC-signed name under the real root. `DaneCheckHookTests` shows the refusal in the hook.
- Commits `fe453033b5` and `a3cb0f88a5`. The second mends tests the name check had hollowed: their server certificates did not name the server,
  so they were refused before any name constraint was read. Dane is at 100% lines and branches with no failing member.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 2b736104 606373a6 dd8a357a efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51497353494 passed
