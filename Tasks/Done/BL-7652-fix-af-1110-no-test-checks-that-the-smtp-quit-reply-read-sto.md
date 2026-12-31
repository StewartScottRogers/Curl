---
id: BL-7652
title: Fix AF-1110: No test checks that the SMTP QUIT reply read stops at the end of the line
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpKeptConnection.cs]
requirement: none
created: 2026-12-30
completed: 2026-12-30
---
# BL-7652 — Fix AF-1110: No test checks that the SMTP QUIT reply read stops at the end of the line

## Goal

The defect the audit office reported as AF-1110 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1110 (Medium, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpKeptConnection.cs:142`

Location: `Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpKeptConnection.cs:142`

`reply[length - 1] != (byte)'\n'` survives as `reply[length + 1]`. The mutant never sees the line end, so after a complete QUIT reply it reads again and waits until the server hangs up, the buffer fills or the read is cancelled. The tests do not notice the extra read.

Reproduction: the audit office's mutation test changed `Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpKeptConnection.cs line 142` as the evidence above describes (the mutant operator is `-1`), and every test still passed. Check it by hand, not with the audit tools: make that one change, run the library's `.UnitTests` project, see a test fail, and revert the change. The audit office reruns its mutation test on the re-audit.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] With the mutant the evidence describes applied by hand at `Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpKeptConnection.cs line 142`, at least one fast test fails, and with it reverted they all pass; Notes name the test that kills it.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

Killed by `ShutDownAsync_ReplyLineArrivingInTwoReads_ReadsNothingPastTheLineEnd`, mutant applied by hand. Tests only. Smtp.UnitTests: 569 passed, 9 skipped.

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: bce44d58 9742157d.
- 2026-12-30: Doing -> Done. Build and fast tests passed in CI run 52873976784.
