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
completed:
---
# BL-6772 - SMTP dot-stuffing and the upload size cannot overflow

## Goal

An SMTP upload whose dot-stuffing grows it past the size limit is sent as curl 8.24.0 sends it, so test1520 passes.

## Context

This is ADR-1641 step 3 (curl 8.24.0), filed by BL-6748. Upstream fix: `smtp: avoid signed overflow in dot-stuffing [142]` (the case is now named "SMTP dot-stuffing and overflowing upload size").

Measured: test1520 (changed) fails at protocol line 5: after the first message upstream goes on with a second connection `EHLO 1520`, `MAIL FROM:<sender@example.com>`, `RCPT TO:<recipient@example.com>`, `DATA`; Curl sends `QUIT` there. Read upstream's `lib/smtp.c` change and `tests/data/test1520` for the stdin that triggers it.

## Acceptance criteria

- [ ] test1520 passes.
- [ ] Case 1520 is added to `Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt`.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the behaviour without the upstream case (ADR-0482).
- [ ] `powershell -NoProfile -File Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates, `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: d9764d42 25859d43 095c3e65 b1ad44ec.
