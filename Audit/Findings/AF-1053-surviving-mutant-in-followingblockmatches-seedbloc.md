---
id: AF-1053
title: Surviving mutant in FollowingBlockMatches (SeedBlocks.cs:137): == control.WeakChecksum(block + 1) && IsBlock(Md4.Hash(window), block + 1) -> ... || IsBlock(...)
auditor: quality
severity: High
status: closed
reason: Re-audit 2026-12-28_1510.md: the reproduction no longer reproduces, and the runner's targeted mutant was killed on the clean audited commit.
key: quality:Extended/Features/DeltaDownload/Curl.Extension.DeltaDownload.UnitLibrary/SeedBlocks.cs:FollowingBlockMatches-and:surviving-mutant
reproduction: mutation Extended/Features/DeltaDownload/Curl.Extension.DeltaDownload.UnitLibrary/SeedBlocks.cs:137:&&
task: BL-6957
tasks: BL-6957
found: 2026-12-19
found-at: 2370b0128cc2bff505670b5ff81808bfc598d8c6
scorecard: 2026-12-19_0307.md
duplicate-of:
closed: 2026-12-28
closed-how: mechanical
closed-by: 2026-12-28_1510.md
---
# AF-1053 - Surviving mutant in FollowingBlockMatches (SeedBlocks.cs:137): == control.WeakChecksum(block + 1) && IsBlock(Md4.Hash(window), block + 1) -> ... || IsBlock(...)

## Summary

High finding from the quality auditor at `Extended/Features/DeltaDownload/Curl.Extension.DeltaDownload.UnitLibrary/SeedBlocks.cs:137`: Surviving mutant in FollowingBlockMatches (SeedBlocks.cs:137): == control.WeakChecksum(block + 1) && IsBlock(Md4.Hash(window), block + 1) -> ... || IsBlock(...). Reported by an auditor flagged unreliable in 2026-12-19_0307.md.

## Evidence

Location: `Extended/Features/DeltaDownload/Curl.Extension.DeltaDownload.UnitLibrary/SeedBlocks.cs:137`

Mutant == control.WeakChecksum(block + 1) && IsBlock(Md4.Hash(window), block + 1) -> ... || IsBlock(...) survived every test in the twin .UnitTests project (seed 875604 sample). With ||, a following block is taken from the seed on a weak rolling-checksum match alone, without the MD4 check, so a weak-checksum collision copies wrong seed bytes into the downloaded file. SeedBlocksTests covers the weak-match-but-MD4-mismatch case only for the first block, never for a following block.

## Reproduction

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Invoke-MutationTest.ps1 -Site Extended/Features/DeltaDownload/Curl.Extension.DeltaDownload.UnitLibrary/SeedBlocks.cs:137:&& -Member FollowingBlockMatches -ExcludeBaselineFailures -TimeoutSeconds 600
```

- Expected: killed
- Actual: survived

## Re-audits

- 2026-12-28 | 2026-12-28_1510.md | reproduces: no | Ran the -Site command: the mutant was killed. Runner's targeted mutation rerun on the clean audited commit: killed.

## Log

- 2026-12-19: filed proposed.
- 2026-12-19: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
- 2026-12-28: accepted -> closed. Re-audit 2026-12-28_1510.md: the reproduction no longer reproduces, and the runner's targeted mutant was killed on the clean audited commit.
