---
id: AF-1081
title: TryReplaceFileAsync_FileInAFolderNotWritableOffWindows_KeepsItsContent ends in Assert.Inconclusive when run as root
auditor: quality
severity: Low
status: closed
reason: Re-audit 2026-12-30_1323.md: the reproduction no longer reproduces.
key: quality:Transfer/Core/Curl.Core.UnitTests/FileSystem/PhysicalFileSystemReplaceTests.cs:TryReplaceFileAsync_FileInAFolderNotWritableOffWindows_KeepsItsContent:ignored-test
reproduction: none
task: BL-7564
tasks: BL-7564
found: 2026-12-28
found-at: cebcce45dba0a59ce9b1352300ba3ca5cf758279
scorecard: 2026-12-28_1510.md
duplicate-of:
closed: 2026-12-30
closed-how: reliable-reaudit
closed-by: 2026-12-30_1323.md
---
# AF-1081 - TryReplaceFileAsync_FileInAFolderNotWritableOffWindows_KeepsItsContent ends in Assert.Inconclusive when run as root

## Summary

Low finding from the quality auditor at `Transfer/Core/Curl.Core.UnitTests/FileSystem/PhysicalFileSystemReplaceTests.cs:77`: TryReplaceFileAsync_FileInAFolderNotWritableOffWindows_KeepsItsContent ends in Assert.Inconclusive when run as root.

## Evidence

Location: `Transfer/Core/Curl.Core.UnitTests/FileSystem/PhysicalFileSystemReplaceTests.cs:77`

Assert.Inconclusive("Root may create a file in a folder that is not writable."); makes the test pass as skipped wherever tests run as root, as in many containers, so the behaviour goes unchecked there without a failure.

## Reproduction

Run from the repository root:

```powershell
Select-String -Path Transfer/Core/Curl.Core.UnitTests/FileSystem/PhysicalFileSystemReplaceTests.cs -Pattern 'Assert.Inconclusive' -SimpleMatch
```

- Expected: No match.
- Actual: Line 77: Assert.Inconclusive("Root may create a file in a folder that is not writable.");

## Re-audits

- 2026-12-30 | 2026-12-30_1323.md | reproduces: no | PhysicalFileSystemReplaceTests.cs holds no Assert.Inconclusive; TryReplaceFileAsync_TemporaryFileRefused_KeepsTheContent injects the refusal instead.

## Log

- 2026-12-28: filed proposed.
- 2026-12-28: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
- 2026-12-30: accepted -> closed. Re-audit 2026-12-30_1323.md: the reproduction no longer reproduces.
