---
id: AF-1082
title: Surviving mutant in SendWithinWindowAsync (GrpcHttp2Call.cs:64): isEndStream: true -> isEndStream: false
auditor: quality
severity: High
status: closed
reason: Re-audit 2026-12-30_1323.md: the reproduction no longer reproduces, and the runner's targeted mutant was killed on the clean audited commit.
key: quality:Extended/Protocols/Grpc/Curl.Extended.Protocol.Grpc.UnitLibrary/Client/GrpcHttp2Call.cs:SendWithinWindowAsync-true:surviving-mutant
reproduction: mutation Extended/Protocols/Grpc/Curl.Extended.Protocol.Grpc.UnitLibrary/Client/GrpcHttp2Call.cs:64:true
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
# AF-1082 - Surviving mutant in SendWithinWindowAsync (GrpcHttp2Call.cs:64): isEndStream: true -> isEndStream: false

## Summary

High finding from the quality auditor at `Extended/Protocols/Grpc/Curl.Extended.Protocol.Grpc.UnitLibrary/Client/GrpcHttp2Call.cs:64`: Surviving mutant in SendWithinWindowAsync (GrpcHttp2Call.cs:64): isEndStream: true -> isEndStream: false.

## Evidence

Location: `Extended/Protocols/Grpc/Curl.Extended.Protocol.Grpc.UnitLibrary/Client/GrpcHttp2Call.cs:64`

The mutant sends the request message without END_STREAM, so the request stream is never half-closed and a real server may wait for more data. It changes request bytes. No Grpc unit test noticed; ServerReflectionClientTests checks isEndStreamSent for the reflection call only.

## Reproduction

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Invoke-MutationTest.ps1 -Site Extended/Protocols/Grpc/Curl.Extended.Protocol.Grpc.UnitLibrary/Client/GrpcHttp2Call.cs:64:true -Member SendWithinWindowAsync -ExcludeBaselineFailures -TimeoutSeconds 600
```

- Expected: killed
- Actual: survived

## Re-audits

- 2026-12-30 | 2026-12-30_1323.md | reproduces: no | Ran the -Site command: killed (GrpcHttp2Call.cs:64 `true`, SendWithinWindowAsync). Runner's targeted mutation rerun on the clean audited commit: killed.

## Log

- 2026-12-28: filed proposed.
- 2026-12-28: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
- 2026-12-30: accepted -> closed. Re-audit 2026-12-30_1323.md: the reproduction no longer reproduces, and the runner's targeted mutant was killed on the clean audited commit.
