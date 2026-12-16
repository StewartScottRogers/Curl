---
id: BL-6760
title: FTP and FTPS stop sending QUIT when they close the control connection, as curl 8.24.0 does
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary, Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitTests, Conformance/Harness/Curl.Conformance.UnitLibrary/UpstreamCaseVerification.cs, Conformance/Harness/Curl.Conformance.UnitTests/UpstreamCaseVerificationTests.cs, Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt, Documentation/Planning/Decisions]
requirement: none
created: 2026-12-16
completed:
---
# BL-6760 — FTP and FTPS stop sending QUIT when they close the control connection, as curl 8.24.0 does

## Goal

FTP and FTPS (and every FTP path in the engine, Libcurl and Api) close the control connection without sending QUIT, as curl 8.24.0 does, and the upstream-case harness compares FTP cases exactly, with no QUIT line ignored.

## Context

Upstream curl commit 8dc5f0cde7 "ftp: stop sending QUIT" (curl/curl #23725, RELEASE-NOTES 8.24.0) removed the FTP_QUIT state, ftp_block_statemach and ftp_quit from lib/ftp.c: ftp_disconnect only marks the connection and the socket closes. About 239 tests/data files dropped the final QUIT from their protocol part; follow-up dcf07dec47 does not bring it back. SMTP, IMAP and POP3 still send QUIT or LOGOUT, unchanged. BL-6747 re-vendored the 8.24.0 test data and made the harness ignore a final QUIT line for FTP-server cases (UpstreamCaseVerification.FtpQuitStrips), which hides the change.

## Acceptance criteria

- [ ] Curl.Original.Protocol.Ftp sends no QUIT on any path (success, failure, kept-connection shutdown, wildcard, -Z, FTPS), and its unit tests assert the control bytes without QUIT.
- [ ] SMTP, IMAP and POP3 still send their QUIT or LOGOUT (their tests unchanged and green).
- [ ] The harness FtpQuitStrips rule and its unit tests are removed, so FTP cases compare exactly.
- [ ] The upstream-case ratchet passes with the rule removed; every FTP case that now passes is added to PassingUpstreamCases.txt, and failures are listed in Notes.
- [ ] A decision ADR records the change, and the FTP library's Internals.md no longer describes QUIT.
- [ ] dotnet build is clean and the fast tests of the Ftp, Engine, Console, Libcurl and Conformance harness projects pass.
- [ ] Measure-CodeQuality.ps1 passes the four gates for each changed production library.

## Notes

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: bb08beaf c7ce829b 6a2560e4 26990f07 c81b0265 e45403e3 5f760d15.
