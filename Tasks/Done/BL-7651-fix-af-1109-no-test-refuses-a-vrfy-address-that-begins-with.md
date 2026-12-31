---
id: BL-7651
title: Fix AF-1109: No test refuses a VRFY address that begins with CR or LF
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpCommandTransfer.cs]
requirement: none
created: 2026-12-30
completed: 2026-12-30
---
# BL-7651 — Fix AF-1109: No test refuses a VRFY address that begins with CR or LF

## Goal

The defect the audit office reported as AF-1109 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1109 (High, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpCommandTransfer.cs:207`

Location: `Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpCommandTransfer.cs:207`

`recipient.AsSpan().IndexOfAny('\r', '\n') >= 0` survives as `> 0`. A recipient whose first character is CR or LF would then be sent in VRFY, which injects a command, instead of failing with exit 43. The test rows are `a@b\r\nDELE x` and `a@b\nDELE x`, both with the line break in the middle.

Reproduction: the audit office's mutation test changed `Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpCommandTransfer.cs line 207` as the evidence above describes (the mutant operator is `>=`), and every test still passed. Check it by hand, not with the audit tools: make that one change, run the library's `.UnitTests` project, see a test fail, and revert the change. The audit office reruns its mutation test on the re-audit.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] With the mutant the evidence describes applied by hand at `Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpCommandTransfer.cs line 207`, at least one fast test fails, and with it reverted they all pass; Notes name the test that kills it.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

Killed by the "CR first" and "LF first" rows of `ExecuteAsync_VrfyRecipientWithLineBreak_QuitsWithExit43BeforeVrfy`, mutant applied by hand. Tests only. Smtp.UnitTests: 569 passed, 9 skipped.

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: 27439745 9742157d.
- 2026-12-30: Doing -> Done. Build and fast tests passed in CI run 52873976784.
