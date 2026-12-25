---
id: BL-6963
title: Fix AF-1059: Surviving mutant in RedactedInEachUrl (HarDocument.cs:200): authorityLength < 0 ? value.Length -> authorityLength <= 0 ? value.Length
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/Har/Curl.Extension.Har.UnitLibrary/HarDocument.cs]
requirement: none
created: 2026-12-19
completed: 2026-12-19
---
# BL-6963 — Fix AF-1059: Surviving mutant in RedactedInEachUrl (HarDocument.cs:200): authorityLength < 0 ? value.Length -> authorityLength <= 0 ? value.Length

## Goal

The defect the audit office reported as AF-1059 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1059 (High, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Extended/Features/Har/Curl.Extension.Har.UnitLibrary/HarDocument.cs:200`

Location: `Extended/Features/Har/Curl.Extension.Har.UnitLibrary/HarDocument.cs:200`

Mutant authorityLength < 0 ? value.Length -> authorityLength <= 0 ? value.Length survived every test in the twin .UnitTests project (seed 875604 sample). For a URL with an empty authority (for example file:///a@b), the mutant scans the rest of the value for @ and redacts a path as if it held user info, which changes the bytes of the HAR file written. No test has an empty-authority URL.

Reproduction: the audit office's mutation test changed `Extended/Features/Har/Curl.Extension.Har.UnitLibrary/HarDocument.cs line 200` as the evidence above describes (the mutant operator is `<`), and every test still passed. Check it by hand, not with the audit tools: make that one change, run the library's `.UnitTests` project, see a test fail, and revert the change. The audit office reruns its mutation test on the re-audit.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] With the mutant the evidence describes applied by hand at `Extended/Features/Har/Curl.Extension.Har.UnitLibrary/HarDocument.cs line 200`, at least one fast test fails, and with it reverted they all pass; Notes name the test that kills it.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

Killed by `HarHeaderRedactionTests.Write_UrlWithEmptyAuthority_IsNotRedactedForAnAtSignInItsPath` (X-Note `file:///a@b`, Link `<file:///dir/a@b>`). Proved by hand: with `<= 0` applied it failed (Assert on `file:///a@b`), reverted, all 46 fast tests pass. No production change.

## Log

- 2026-12-19: Created.
- 2026-12-19: Backlog -> Doing. Criteria at claim: 873a8dc8 9742157d.
- 2026-12-19: Doing -> Done. Added a test with an empty-authority URL that kills the <= 0 mutant; proved by hand
