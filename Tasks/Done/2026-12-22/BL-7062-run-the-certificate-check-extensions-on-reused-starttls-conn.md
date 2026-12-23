---
id: BL-7062
title: Run the certificate-check extensions on reused STARTTLS connections and FTPS data connections
priority: High
assignee: Claude
pipeline: feature
depends-on: [BL-7069]
touches: [Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/Certificates/CertificateCheckingConnector.cs]
requirement: none
created: 2026-12-22
completed: 2026-12-22
---
# BL-7062 — Run the certificate-check extensions on reused STARTTLS connections and FTPS data connections

## Goal

`--mldsa-verify`, `--require-sct` and `--dane` check, or refuse, every TLS connection a transfer uses, including a reused connection upgraded with STARTTLS and an FTPS data connection.

## Context

Found while fixing BL-6982 (ADR-1682), which made these checks run over HTTP/3 and on reused HTTP/2 and HTTP/3 connections. These two routes were left unchecked, so the protection the user asked for is skipped without notice. Reported by the lane from its work there; confirm each route first.

## Acceptance criteria

- [x] A test shows a reused STARTTLS connection whose chain fails a check ends with exit 60.
- [x] A test shows an FTPS data connection whose chain fails a check ends with exit 60 (or an ADR states why the control connection's check covers it).
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- 2026-12-22: BL-7069 (4c6fa1272d, ADR-1690) settled the FTPS half: a data connection is checked on its control connection's chain, and a refused one exits 60. Only reused STARTTLS connections are left.
- 2026-12-22: Fixed by the commit "fix(extensions): BL-7062 check a kept FTP control connection's chain before reusing it" (ADR-1715). Cause: the pool knows a connection `AUTH TLS` secured only as the plaintext one it was opened as, so the checks took its reuse for a connection without TLS. Before the fix, through the production composition, `--ftp-ssl-control` in a `--next` group with `--mldsa-verify` downloaded with exit 0, and `--ssl-reqd` sent `RETR` before the data connection was refused.
- 2026-12-22: SMTP, IMAP and POP3 did not reproduce: they never keep a connection `STARTTLS` secured, which `ReusedStartTlsCertificateCheckTests` pins. LDAP, NATS and XMPP keep no connection either (read, not tested).
- 2026-12-22: The FTPS data connection criterion is met by BL-7069's `FtpsCertificateCheckTests.RunAsync_CheckRefusesTheDataConnectionsChain_ExitsSixtyAndWritesNothing`, which passes.
- 2026-12-22: Fast tests passed on Windows: Protocol.Abstractions 2107, Extension.Abstractions 226, Ftp 1474, Console 3865, Conformance.Extended 1749. `Curl.Conformance.UnitTests` was not run (stopped for a reboot). Gates were scored from the three changed libraries' own UnitTests only: every changed member is inside them. The full measurement is left to CI's quality job. Follow-ups: BL-7097, BL-7098.
- 2026-12-22: CI run 51168249836 (18a2f634ab): Build and test passed on Windows and Linux, and Quality gates (windows-latest) passed. macOS had not run yet.

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: b192ca8e 2b7e776f c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. Fixed and pushed; CI run 51168249836 (18a2f634ab) passed the build, fast tests and quality gates on Windows and the build and fast tests on Linux.
