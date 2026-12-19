---
id: BL-6964
title: Fix AF-1060: Surviving mutant in Redacted (HarTransferHook.cs:43): at < 0 ? url -> at <= 0 ? url
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/Har/Curl.Extension.Har.UnitLibrary/HarTransferHook.cs]
requirement: none
created: 2026-12-19
completed: 2026-12-19
---
# BL-6964 — Fix AF-1060: Surviving mutant in Redacted (HarTransferHook.cs:43): at < 0 ? url -> at <= 0 ? url

## Goal

The defect the audit office reported as AF-1060 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1060 (High, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Extended/Features/Har/Curl.Extension.Har.UnitLibrary/HarTransferHook.cs:43`

Location: `Extended/Features/Har/Curl.Extension.Har.UnitLibrary/HarTransferHook.cs:43`

Mutant at < 0 ? url -> at <= 0 ? url survived every test in the twin .UnitTests project (seed 875604 sample). With <=, a URL whose user info is empty (http://@host/) is no longer rewritten with the redaction marker, so the HAR file records it differently. No test has an @ directly after the authority start.

Reproduction: the audit office's mutation test changed `Extended/Features/Har/Curl.Extension.Har.UnitLibrary/HarTransferHook.cs line 43` as the evidence above describes (the mutant operator is `<`), and every test still passed. Check it by hand, not with the audit tools: make that one change, run the library's `.UnitTests` project, see a test fail, and revert the change. The audit office reruns its mutation test on the re-audit.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] With the mutant the evidence describes applied by hand at `Extended/Features/Har/Curl.Extension.Har.UnitLibrary/HarTransferHook.cs line 43`, at least one fast test fails, and with it reverted they all pass; Notes name the test that kills it.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

Killed by the new DataRow `http://@example.com/` -> `http://REDACTED:REDACTED@example.com/` in `HarTransferHookTests.Redacted_AUrl_ReplacesOnlyTheUserInfo`. Applied the mutant by hand (`at <= 0 ? url`): that case failed (expected the marker, got the URL unchanged); reverted: 46 passed, 0 failed, 1 skipped. Test-only change, so no Measure-CodeQuality run.

## Log

- 2026-12-19: Created.
- 2026-12-19: Backlog -> Doing. Criteria at claim: 59ee5dbb 9742157d.
- 2026-12-19: Doing -> Done. Added DataRow for empty user info; mutant at <= 0 fails it by hand, reverted passes
