---
id: AF-1084
title: Surviving mutant in Utf8ReaderOver (WebSocketReplExtension.cs:41): byte order mark detection false -> true
auditor: quality
severity: High
status: proposed
reason:
key: quality:Extended/Features/WebSocketRepl/Curl.Extension.WebSocketRepl.UnitLibrary/WebSocketReplExtension.cs:Utf8ReaderOver-false:surviving-mutant
reproduction: mutation Extended/Features/WebSocketRepl/Curl.Extension.WebSocketRepl.UnitLibrary/WebSocketReplExtension.cs:41:false
task: none
tasks:
found: 2026-12-28
found-at: cebcce45dba0a59ce9b1352300ba3ca5cf758279
scorecard: 2026-12-28_1510.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1084 - Surviving mutant in Utf8ReaderOver (WebSocketReplExtension.cs:41): byte order mark detection false -> true

## Summary

High finding from the quality auditor at `Extended/Features/WebSocketRepl/Curl.Extension.WebSocketRepl.UnitLibrary/WebSocketReplExtension.cs:41`: Surviving mutant in Utf8ReaderOver (WebSocketReplExtension.cs:41): byte order mark detection false -> true.

## Evidence

Location: `Extended/Features/WebSocketRepl/Curl.Extension.WebSocketRepl.UnitLibrary/WebSocketReplExtension.cs:41`

The documentation says the reader decodes as UTF-8 with no byte order mark expected. With the mutant, piped input that starts with a UTF-8 mark loses it, and input that starts with FF FE is decoded as UTF-16, so other bytes go into the text frames sent. FitnessExt154Tests feeds only a plain UTF-8 line.

## Reproduction

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Invoke-MutationTest.ps1 -Site Extended/Features/WebSocketRepl/Curl.Extension.WebSocketRepl.UnitLibrary/WebSocketReplExtension.cs:41:false -Member Utf8ReaderOver -ExcludeBaselineFailures -TimeoutSeconds 600
```

- Expected: killed
- Actual: survived

## Re-audits

## Log

- 2026-12-28: filed proposed.
