---
id: AF-1083
title: Surviving mutant in ParseCustomHeader (GrpcRequestHeaders.cs:127): colon >= 0 -> colon > 0
auditor: quality
severity: High
status: closed
reason: Re-audit 2026-12-30_1323.md: the reproduction no longer reproduces, and the runner's targeted mutant was killed on the clean audited commit.
key: quality:Extended/Protocols/Grpc/Curl.Extended.Protocol.Grpc.UnitLibrary/Wire/GrpcRequestHeaders.cs:static-ge:surviving-mutant
reproduction: mutation Extended/Protocols/Grpc/Curl.Extended.Protocol.Grpc.UnitLibrary/Wire/GrpcRequestHeaders.cs:127:>=
task: BL-7566
tasks: BL-7566
found: 2026-12-28
found-at: cebcce45dba0a59ce9b1352300ba3ca5cf758279
scorecard: 2026-12-28_1510.md
duplicate-of:
closed: 2026-12-30
closed-how: mechanical
closed-by: 2026-12-30_1323.md
---
# AF-1083 - Surviving mutant in ParseCustomHeader (GrpcRequestHeaders.cs:127): colon >= 0 -> colon > 0

## Summary

High finding from the quality auditor at `Extended/Protocols/Grpc/Curl.Extended.Protocol.Grpc.UnitLibrary/Wire/GrpcRequestHeaders.cs:127`: Surviving mutant in ParseCustomHeader (GrpcRequestHeaders.cs:127): colon >= 0 -> colon > 0.

## Evidence

Location: `Extended/Protocols/Grpc/Curl.Extended.Protocol.Grpc.UnitLibrary/Wire/GrpcRequestHeaders.cs:127`

A -H value starting with a colon and ending in a semicolon, such as ':path;', names no header today and is dropped. With the mutant it parses as the header ':path' with no value, and Store then removes the real :path pseudo-header from the request. That changes request bytes, and no test gives a -H value that starts with a colon this way.

## Reproduction

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Invoke-MutationTest.ps1 -Site Extended/Protocols/Grpc/Curl.Extended.Protocol.Grpc.UnitLibrary/Wire/GrpcRequestHeaders.cs:127:>= -Member static -ExcludeBaselineFailures -TimeoutSeconds 600
```

- Expected: killed
- Actual: survived

## Re-audits

- 2026-12-30 | 2026-12-30_1323.md | reproduces: no | Ran the -Site command: killed (GrpcRequestHeaders.cs:127 `>=`). Runner's targeted mutation rerun on the clean audited commit: killed.

## Log

- 2026-12-28: filed proposed.
- 2026-12-28: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
- 2026-12-30: accepted -> closed. Re-audit 2026-12-30_1323.md: the reproduction no longer reproduces, and the runner's targeted mutant was killed on the clean audited commit.
