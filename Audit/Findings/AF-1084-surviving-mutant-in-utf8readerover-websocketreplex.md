---
id: AF-1084
title: Surviving mutant in Utf8ReaderOver (WebSocketReplExtension.cs:41): byte order mark detection false -> true
auditor: quality
severity: High
status: closed
reason: Re-audit 2026-12-30_1323.md: the reproduction no longer reproduces, and the runner's targeted mutant was killed on the clean audited commit.
key: quality:Extended/Features/WebSocketRepl/Curl.Extension.WebSocketRepl.UnitLibrary/WebSocketReplExtension.cs:Utf8ReaderOver-false:surviving-mutant
reproduction: mutation Extended/Features/WebSocketRepl/Curl.Extension.WebSocketRepl.UnitLibrary/WebSocketReplExtension.cs:41:false
task: BL-7567
tasks: BL-7567
found: 2026-12-28
found-at: cebcce45dba0a59ce9b1352300ba3ca5cf758279
scorecard: 2026-12-28_1510.md
duplicate-of:
closed: 2026-12-30
closed-how: mechanical
closed-by: 2026-12-30_1323.md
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

- 2026-12-30 | 2026-12-30_1323.md | reproduces: no | Ran the -Site command: killed (WebSocketReplExtension.cs:41 `false`, Utf8ReaderOver). Runner's targeted mutation rerun on the clean audited commit: killed.

## Log

- 2026-12-28: filed proposed.
- 2026-12-28: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
- 2026-12-30: accepted -> closed. Re-audit 2026-12-30_1323.md: the reproduction no longer reproduces, and the runner's targeted mutant was killed on the clean audited commit.
