---
id: AF-1079
title: Members_OfAGrpcTransfer_AreTheTransfersOwnAndTheProtoFile compares about 40 unset members, default with default
auditor: quality
severity: Low
status: proposed
reason:
key: quality:Extended/Protocols/Grpc/Curl.Extended.Protocol.Grpc.UnitTests/Client/GrpcProtoContextTests.cs:Members_OfAGrpcTransfer_AreTheTransfersOwnAndTheProtoFile:weak-assertion
reproduction: none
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
# AF-1079 - Members_OfAGrpcTransfer_AreTheTransfersOwnAndTheProtoFile compares about 40 unset members, default with default

## Summary

Low finding from the quality auditor at `Extended/Protocols/Grpc/Curl.Extended.Protocol.Grpc.UnitTests/Client/GrpcProtoContextTests.cs:10`: Members_OfAGrpcTransfer_AreTheTransfersOwnAndTheProtoFile compares about 40 unset members, default with default.

## Evidence

Location: `Extended/Protocols/Grpc/Curl.Extended.Protocol.Grpc.UnitTests/Client/GrpcProtoContextTests.cs:10`

The inner context sets eight members (Url, Output, HeaderOutput, DumpHeaderOutput, MaxTime, PostData, TimeProvider, CancellationToken). The other asserted members, such as Credentials, ResumeFrom, SslLevel and ConnectTimeout, keep their defaults, so a GrpcProtoContext member that returned its default instead of forwarding would pass.

## Reproduction

Run from the repository root:

```powershell
Select-String -Path Extended/Protocols/Grpc/Curl.Extended.Protocol.Grpc.UnitTests/Client/GrpcProtoContextTests.cs -Pattern 'Members_OfAGrpcTransfer' -SimpleMatch -Context 0,14
```

- Expected: Each forwarded member that is asserted has a non-default value in the inner context.
- Actual: Only eight members are set; the rest are compared default with default.

## Re-audits

## Log

- 2026-12-28: filed proposed.
