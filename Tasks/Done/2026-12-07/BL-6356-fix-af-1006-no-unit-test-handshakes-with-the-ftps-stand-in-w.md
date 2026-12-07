---
id: BL-6356
title: Fix AF-1006: No unit test handshakes with the FTPS stand-in without a client certificate
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Conformance.UnitLibrary]
requirement: none
created: 2026-12-04
completed: 2026-12-04
---
# BL-6356 — Fix AF-1006: No unit test handshakes with the FTPS stand-in without a client certificate

## Goal

The defect the audit office reported as AF-1006 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1006 (Medium, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Curl.Conformance.UnitLibrary/FtpsServerConnector.cs:28`

Location: `Curl.Conformance.UnitLibrary/FtpsServerConnector.cs:28`

'private readonly TlsServerOptions options = new(certificate, [], false);' (RequestClientCertificate) mutated to 'true' survived. TlsServerOptions' verifier 'fails the handshake without one', so every ftps upstream case would fail. The only test that runs them, UpstreamCase_RunThroughCurl_HoldsTheRatchet, already fails on the baseline and was left out, and no unit test covers it.

Reproduction: the audit office's mutation test changed `Curl.Conformance.UnitLibrary/FtpsServerConnector.cs line 28` as the evidence above describes (the mutant operator is `false`), and every test still passed. Check it by hand, not with the audit tools: make that one change, run the library's `.UnitTests` project, see a test fail, and revert the change. The audit office reruns its mutation test on the re-audit.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] With the mutant the evidence describes applied by hand at `Curl.Conformance.UnitLibrary/FtpsServerConnector.cs line 28`, at least one fast test fails, and with it reverted they all pass; Notes name the test that kills it.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

Killed by FtpsServerConnectorTests.ConnectAsync_FtpsPort_HandshakesLikeAServerThatDoesNotRequestAClientCertificate (compares the client certificate selection count with a reference TlsRelayConnection built with RequestClientCertificate false).

## Log

- 2026-12-04: Created.
- 2026-12-04: Added the test; mutant at FtpsServerConnector.cs:28 (true) fails it, reverted.
- 2026-12-04: Backlog -> Doing. lane work Criteria at claim: 1b90b4d1 9742157d.
- 2026-12-04: Doing -> Done. test added, mutant killed
