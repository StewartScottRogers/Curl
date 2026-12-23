---
id: BL-7114
title: Fix flaky CI test XmppTransferSurfaceCases: ObjectDisposedException on the TLS credential handle under load
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Conformance/Extended/Curl.Conformance.Extended.UnitTests/CurlSurface/Transfer/MessagingStreams/XmppTransferSurfaceCases.cs]
requirement: none
created: 2026-12-22
completed:
---
# BL-7114 — Fix flaky CI test XmppTransferSurfaceCases: ObjectDisposedException on the TLS credential handle under load

## Goal

`Fail_SuccessfulQuery_WritesTheReplyAndExits0` for `xmpps` passes every time, including on a loaded machine.

## Context

Seen once 2026-12-22 (lane 4, during BL-7017, unrelated FTP change) in a `Measure-CodeQuality.ps1 -Library` run with many test projects at once: `DataRow ("xmpps","CurlSurface:Fail-Xmpps-2")` threw `System.ObjectDisposedException: Cannot access a disposed object. Object name: SafeFreeCredential_SECURITY` from `SafeCredentialReference.CreateReference`. Not reproduced or investigated: whether the test or a product TLS credential is disposed early is unknown.

## Acceptance criteria

- [ ] The cause of the disposed credential is named in Notes, fixed in the test or the product as it lies, and the test passes in the fast run.

## Notes

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: eaf7ded3.
