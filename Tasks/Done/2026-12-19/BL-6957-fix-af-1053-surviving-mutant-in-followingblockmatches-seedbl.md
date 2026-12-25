---
id: BL-6957
title: Fix AF-1053: Surviving mutant in FollowingBlockMatches (SeedBlocks.cs:137): == control.WeakChecksum(block + 1) && IsBlock(Md4.Hash(window), block + 1) -> ... || IsBlock(...)
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/DeltaDownload/Curl.Extension.DeltaDownload.UnitLibrary/SeedBlocks.cs]
requirement: none
created: 2026-12-19
completed: 2026-12-19
---
# BL-6957 — Fix AF-1053: Surviving mutant in FollowingBlockMatches (SeedBlocks.cs:137): == control.WeakChecksum(block + 1) && IsBlock(Md4.Hash(window), block + 1) -> ... || IsBlock(...)

## Goal

The defect the audit office reported as AF-1053 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1053 (High, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Extended/Features/DeltaDownload/Curl.Extension.DeltaDownload.UnitLibrary/SeedBlocks.cs:137`

Location: `Extended/Features/DeltaDownload/Curl.Extension.DeltaDownload.UnitLibrary/SeedBlocks.cs:137`

Mutant == control.WeakChecksum(block + 1) && IsBlock(Md4.Hash(window), block + 1) -> ... || IsBlock(...) survived every test in the twin .UnitTests project (seed 875604 sample). With ||, a following block is taken from the seed on a weak rolling-checksum match alone, without the MD4 check, so a weak-checksum collision copies wrong seed bytes into the downloaded file. SeedBlocksTests covers the weak-match-but-MD4-mismatch case only for the first block, never for a following block.

Reproduction: the audit office's mutation test changed `Extended/Features/DeltaDownload/Curl.Extension.DeltaDownload.UnitLibrary/SeedBlocks.cs line 137` as the evidence above describes (the mutant operator is `&&`), and every test still passed. Check it by hand, not with the audit tools: make that one change, run the library's `.UnitTests` project, see a test fail, and revert the change. The audit office reruns its mutation test on the re-audit.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] With the mutant the evidence describes applied by hand at `Extended/Features/DeltaDownload/Curl.Extension.DeltaDownload.UnitLibrary/SeedBlocks.cs line 137`, at least one fast test fails, and with it reverted they all pass; Notes name the test that kills it.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

- Killed by `SeedBlocksTests.Find_SequenceMatchesOf2_FollowingWindowWhoseWeakChecksumMatchesButNotItsMd4_DoesNotTakeTheBlock_Zsync06HashLengths` (target "CCCCAAAA", seed "CCCC@BB@", 2,4,16). Mutant (`||` at SeedBlocks.cs:137) applied by hand: 1 failed, 67 passed; reverted: 68 passed. No production code changed.

## Log

- 2026-12-19: Created.
- 2026-12-19: Backlog -> Doing. Criteria at claim: cc9b0311 9742157d.
- 2026-12-19: Doing -> Done. Added a test for a following block whose weak checksum matches but MD4 does not; it kills the || mutant at SeedBlocks.cs:137.
