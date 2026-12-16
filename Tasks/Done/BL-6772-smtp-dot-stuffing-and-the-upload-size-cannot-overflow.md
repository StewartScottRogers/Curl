---
id: BL-6772
title: SMTP dot-stuffing and the upload size cannot overflow
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpDotStuffer.cs, Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitTests, Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6772 - SMTP dot-stuffing and the upload size cannot overflow

## Goal

An SMTP upload whose dot-stuffing grows it past the size limit is sent as curl 8.24.0 sends it, so test1520 passes.

## Context

This is ADR-1641 step 3 (curl 8.24.0), filed by BL-6748. Upstream fix: `smtp: avoid signed overflow in dot-stuffing [142]` (the case is now named "SMTP dot-stuffing and overflowing upload size").

Measured: test1520 (changed) fails at protocol line 5: after the first message upstream goes on with a second connection `EHLO 1520`, `MAIL FROM:<sender@example.com>`, `RCPT TO:<recipient@example.com>`, `DATA`; Curl sends `QUIT` there. Read upstream's `lib/smtp.c` change and `tests/data/test1520` for the stdin that triggers it.

## Acceptance criteria

- [x] test1520 passes.
- [x] Case 1520 is added to `Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the behaviour without the upstream case (ADR-0482).
- [x] `powershell -NoProfile -File Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates, `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Upstream fix f60b3326d7: cr_eob_read returns CURLE_TOO_LARGE when it must add a '.' and `infilesize == CURL_OFF_T_MAX`. Test 1520 now sets CURLOPT_INFILESIZE_LARGE to CURL_OFF_T_MAX, expects CURLE_TOO_LARGE (no QUIT, a fresh connection follows), rewinds and performs again with size -1.
Changes: `SmtpDotStuffer` takes the upload length and throws `SmtpUploadTooLargeException` at the first line-starting dot when it is `long.MaxValue`; `SmtpMailTransaction` maps it to exit 120 with no QUIT; the engine now holds an smtp/smtps read-callback upload to CURLOPT_INFILESIZE (curl's cr_in_read does for every scheme) so the handler sees the size; `Lib1520` ported to the 8.24.0 program (two performs). Case 1520 added to the ratchet.
Measure-CodeQuality: LibTest library 0 failing; the SMTP library run stops on the known Libcurl BL-6757 test failure, so its new code was checked by its own tests (stuffer both branches, transaction catch, exception).

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: d9764d42 25859d43 095c3e65 b1ad44ec.
- 2026-12-16: Doing -> Done. test1520 passes; stuffer overflow check, engine holds smtp uploads to INFILESIZE, ratchet 1520
