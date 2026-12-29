---
id: AF-1085
title: Surviving mutant in TargetOf (GrpcProtocolHandler.cs:266): Port >= 0 -> Port > 0
auditor: quality
severity: Medium
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: quality:Extended/Protocols/Grpc/Curl.Extended.Protocol.Grpc.UnitLibrary/Client/GrpcProtocolHandler.cs:TargetOf-ge:surviving-mutant
reproduction: mutation Extended/Protocols/Grpc/Curl.Extended.Protocol.Grpc.UnitLibrary/Client/GrpcProtocolHandler.cs:266:>=
task: BL-7566
tasks: BL-7566
found: 2026-12-28
found-at: cebcce45dba0a59ce9b1352300ba3ca5cf758279
scorecard: 2026-12-28_1510.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1085 - Surviving mutant in TargetOf (GrpcProtocolHandler.cs:266): Port >= 0 -> Port > 0

## Summary

Medium finding from the quality auditor at `Extended/Protocols/Grpc/Curl.Extended.Protocol.Grpc.UnitLibrary/Client/GrpcProtocolHandler.cs:266`: Surviving mutant in TargetOf (GrpcProtocolHandler.cs:266): Port >= 0 -> Port > 0.

## Evidence

Location: `Extended/Protocols/Grpc/Curl.Extended.Protocol.Grpc.UnitLibrary/Client/GrpcProtocolHandler.cs:266`

The mutant treats an explicit port 0 in a grpc:// URL as no port and connects to the scheme's default port instead. The code draws that line on purpose, and no test gives a URL with port 0.

## Reproduction

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Invoke-MutationTest.ps1 -Site Extended/Protocols/Grpc/Curl.Extended.Protocol.Grpc.UnitLibrary/Client/GrpcProtocolHandler.cs:266:>= -Member TargetOf -ExcludeBaselineFailures -TimeoutSeconds 600
```

- Expected: killed
- Actual: survived

## Re-audits

## Log

- 2026-12-28: filed proposed.
- 2026-12-28: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
