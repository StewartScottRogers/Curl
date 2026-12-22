---
id: BL-7069
title: Keep FTPS control-to-data session resumption under the certificate-check extensions
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/CurlComposition.cs, Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltTlsProvider.cs]
requirement: none
created: 2026-12-22
completed:
---
# BL-7069 — Keep FTPS control-to-data session resumption under the certificate-check extensions

## Goal

An FTPS transfer with `--dane`, `--require-sct` or `--mldsa-verify` works against a server that requires the data connection to reuse the control connection's TLS session.

## Context

A regression from BL-6982, found by its review and confirmed in the code: `CurlComposition.TlsOptionsUnderChecks` turns the session cache off for the whole option group, so the FTP data connection no longer offers the control connection's session. vsftpd's default `require_ssl_reuse=YES` (ADR-1468) then refuses it. On Windows the same option also moves the group to the hand-built client. A resumed data connection can stand on the control connection's checked chain; a session loaded from `--ssl-sessions` cannot. The review also found the tests miss the production wiring: undoing the calls to `TlsOptionsUnderChecks`, or the checking connector, would leave them green.

## Acceptance criteria

- [ ] A test shows the FTPS data connection offers the control connection's session while a check is active, and that a control connection which failed its check never gets that far.
- [ ] A session from `--ssl-sessions` or another transfer still never skips a check.
- [ ] A test fails if the console's composition stops applying `TlsOptionsUnderChecks` or the checking connector.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: eb2ef07b fe9ad901 cc4a0425 c271975f efc6e1b7.
