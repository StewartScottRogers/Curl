---
id: BL-7114
title: Fix flaky CI test XmppTransferSurfaceCases: ObjectDisposedException on the TLS credential handle under load
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Conformance/Extended/Curl.Conformance.Extended.UnitLibrary/Harness/ReferenceCertificate.cs, Conformance/Extended/Curl.Conformance.Extended.UnitTests/Harness/ReferenceCertificateTests.cs]
requirement: none
created: 2026-12-22
completed: 2026-12-22
---
# BL-7114 — Fix flaky CI test XmppTransferSurfaceCases: ObjectDisposedException on the TLS credential handle under load

## Goal

`Fail_SuccessfulQuery_WritesTheReplyAndExits0` for `xmpps` passes every time, including on a loaded machine.

## Context

Seen once 2026-12-22 (lane 4, during BL-7017, unrelated FTP change) in a `Measure-CodeQuality.ps1 -Library` run with many test projects at once: `DataRow ("xmpps","CurlSurface:Fail-Xmpps-2")` threw `System.ObjectDisposedException: Cannot access a disposed object. Object name: SafeFreeCredential_SECURITY` from `SafeCredentialReference.CreateReference`. Not reproduced or investigated: whether the test or a product TLS credential is disposed early is unknown.

## Acceptance criteria

- [x] The cause of the disposed credential is named in Notes, fixed in the test or the product as it lies, and the test passes in the fast run.

## Notes

Cause: a race in .NET's own process-wide TLS credential cache, `SslSessionsCache`, not a disposal in the product or in the case.
Disposal order read: the harness awaits every server task before `TransferSurfaceRoute` disposes the certificate, and the XMPP handler
disposes its flow and connection only after the transfer. In the runtime (release/10.0), a server credential is cached per certificate
thumbprint; when an insert makes the count a multiple of 32, every entry is released and retaken by `SafeCredentialReference.CreateReference`,
which checks `IsClosed` and then `DangerousAddRef`; another handshake releasing the last reference between the two throws. The reference
harness made a new certificate for every route, so every TLS run inserted an entry. Same cause as BL-6070, which fixed one folder only.

Fix: `ReferenceCertificate.CreateSelfSigned` signs one certificate per host name per process and returns a reloaded copy, so these
routes add no further entries and the count stays below the first shrink. The runtime's window itself cannot be forced from a test;
`ReferenceCertificateTests.CreateSelfSigned_CalledAgainForAHost_AddsNoNewCredentialCacheKey` pins the precondition and failed before the
fix. Curl itself (one process per command) is unaffected, and its client handshake catches and reports any such exception.
Verified on Windows: Curl.Conformance.Extended.UnitTests 1751 passed, 1 skipped; no failing member in Curl.Conformance.Extended.UnitLibrary.

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: eaf7ded3.
- 2026-12-22: Doing -> Done. CI run 51253904162 passed on Windows, Linux and quality; macOS tests are skipped
