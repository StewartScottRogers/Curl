---
id: BL-7125
title: Refuse a --sigstore-bundle bundle whose RFC 3161 timestamp does not verify
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/Sigstore]
requirement: none
created: 2026-12-22
completed: 2026-12-22
---
# BL-7125 — Refuse a --sigstore-bundle bundle whose RFC 3161 timestamp does not verify

## Goal

A bundle fails with exit 60 when it carries an RFC 3161 timestamp that no timestamp authority of the trusted root made, even when a signed entry timestamp already dates its signature.

## Context

Found in BL-7082. The Sigstore client specification section 4.2.1 says a verifier that uses the timestamping service MUST abort when a timestamp does not verify; `SigstoreVerification` drops such a timestamp and goes on with the signed entry timestamp (ADR-1696), which still proves the signing time. Measured on Windows: sigstore-conformance (commit c1624868) `intoto-tsa-timestamp-outside-cert-validity_fail` is accepted, because its timestamp is dropped. Refusing every dropped timestamp is not enough: the valid `intoto-with-custom-trust-root` has the same authority. Measured there: its token's signature verifies, but that certificate's authority key identifier equals its own subject key identifier. Not proven: that this is why the Windows chain engine does not chain it to its root. So the task may need its own path check for the timestamp authority. A trusted root without timestamp authorities, such as the built-in one, must go on ignoring timestamps: public bundles carry both kinds.

## Acceptance criteria

- [x] Tests refuse `intoto-tsa-timestamp-outside-cert-validity_fail` and a timestamp by an unknown authority beside a good signed entry timestamp, and accept `intoto-with-custom-trust-root` and the genuine bundles in `Samples`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Done in session lane 4 (ADR-1771). Cause: `SigstoreVerification` took the times of the timestamps that verified and dropped the others. Now every RFC 3161 timestamp must verify when the trusted root lists a timestamp authority, or the transfer fails with exit 60; a trusted root without one, the built-in one included, goes on ignoring them.

The certificate of the authority in `intoto-with-custom-trust-root` was measured: Windows builds a chain of one for it and reports an untrusted root. New tests with a certificate made the same way (its authority key identifier is its own subject key identifier) show the same and pass with a check by hand of the last link, made only for a certificate the trusted root itself lists. `Samples/public-good-trusted-root.json` is now the current one of sigstore/root-signing, since the old copy lacks the timestamp authority the public bundles use.

Measured with sigstore-conformance c1624868: 77 of its 80 bundles are judged right (76 before); the other three are BL-7122. Seen failing first: 9 tests with the two checks switched off. The fast tests of Sigstore (299), Conformance.Extended, Composition and Console pass on Windows; the solution-wide build and tests were not run here.

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: c52d00cd c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51263966395 passed on Windows, Linux and quality; macOS tests are skipped
