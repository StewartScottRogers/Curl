---
id: AF-1081
title: TryReplaceFileAsync_FileInAFolderNotWritableOffWindows_KeepsItsContent ends in Assert.Inconclusive when run as root
auditor: quality
severity: Low
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: quality:Transfer/Core/Curl.Core.UnitTests/FileSystem/PhysicalFileSystemReplaceTests.cs:TryReplaceFileAsync_FileInAFolderNotWritableOffWindows_KeepsItsContent:ignored-test
reproduction: none
task: BL-7564
tasks: BL-7564
found: 2026-12-28
found-at: cebcce45dba0a59ce9b1352300ba3ca5cf758279
scorecard: 2026-12-28_1510.md
duplicate-of:
closed:
closed-how:
closed-by:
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

## Log

- 2026-12-28: filed proposed.
- 2026-12-28: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
