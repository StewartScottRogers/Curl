---
id: BL-7566
title: Make the gRPC tests catch the faults the audit put in
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Extended/Protocols/Grpc]
requirement: none
created: 2026-12-28
completed: 2026-12-28
---
# BL-7566 — Make the gRPC tests catch the faults the audit put in

## Goal

Every test named below fails when the behaviour it names is broken.

## Context

From the quality and security auditors of audit 20261228-151006 at cebcce45db, checked against the planted faults by the coordinating session: none of these is planted. The audit files its own findings when it ends; the keys link them to this task.

- **ReadAndWrite_GoToTheConnection checks the number of bytes read, never the bytes** (Low, `Extended/Protocols/Grpc/Curl.Extended.Protocol.Grpc.UnitTests/Client/ConnectionStreamTests.cs:8`)
  - Key: `quality:Extended/Protocols/Grpc/Curl.Extended.Protocol.Grpc.UnitTests/Client/ConnectionStreamTests.cs:ReadAndWrite_GoToTheConnection:weak-assertion`
  - The connection is scripted with bytes 1 and 2, and the test asserts read is 2 but never looks at buffer. A read that returned the count without filling the caller's buffer would pass.
- **Members_OfAGrpcTransfer_AreTheTransfersOwnAndTheProtoFile compares about 40 unset members, default with default** (Low, `Extended/Protocols/Grpc/Curl.Extended.Protocol.Grpc.UnitTests/Client/GrpcProtoContextTests.cs:10`)
  - Key: `quality:Extended/Protocols/Grpc/Curl.Extended.Protocol.Grpc.UnitTests/Client/GrpcProtoContextTests.cs:Members_OfAGrpcTransfer_AreTheTransfersOwnAndTheProtoFile:weak-assertion`
  - The inner context sets eight members (Url, Output, HeaderOutput, DumpHeaderOutput, MaxTime, PostData, TimeProvider, CancellationToken). The other asserted members, such as Credentials, ResumeFrom, SslLevel and ConnectTimeout, keep their defaults, so a GrpcProtoContext member that returned its default instead of forwarding would pass.
- **Surviving mutant in SendWithinWindowAsync (GrpcHttp2Call.cs:64): isEndStream: true -> isEndStream: false** (High, `Extended/Protocols/Grpc/Curl.Extended.Protocol.Grpc.UnitLibrary/Client/GrpcHttp2Call.cs:64`)
  - Key: `quality:Extended/Protocols/Grpc/Curl.Extended.Protocol.Grpc.UnitLibrary/Client/GrpcHttp2Call.cs:SendWithinWindowAsync-true:surviving-mutant`
  - The mutant sends the request message without END_STREAM, so the request stream is never half-closed and a real server may wait for more data. It changes request bytes. No Grpc unit test noticed; ServerReflectionClientTests checks isEndStreamSent for the reflection call only.
- **Surviving mutant in ParseCustomHeader (GrpcRequestHeaders.cs:127): colon >= 0 -> colon > 0** (High, `Extended/Protocols/Grpc/Curl.Extended.Protocol.Grpc.UnitLibrary/Wire/GrpcRequestHeaders.cs:127`)
  - Key: `quality:Extended/Protocols/Grpc/Curl.Extended.Protocol.Grpc.UnitLibrary/Wire/GrpcRequestHeaders.cs:static-ge:surviving-mutant`
  - A -H value starting with a colon and ending in a semicolon, such as ':path;', names no header today and is dropped. With the mutant it parses as the header ':path' with no value, and Store then removes the real :path pseudo-header from the request. That changes request bytes, and no test gives a -H value that starts with a colon this way.
- **Surviving mutant in TargetOf (GrpcProtocolHandler.cs:266): Port >= 0 -> Port > 0** (Medium, `Extended/Protocols/Grpc/Curl.Extended.Protocol.Grpc.UnitLibrary/Client/GrpcProtocolHandler.cs:266`)
  - Key: `quality:Extended/Protocols/Grpc/Curl.Extended.Protocol.Grpc.UnitLibrary/Client/GrpcProtocolHandler.cs:TargetOf-ge:surviving-mutant`
  - The mutant treats an explicit port 0 in a grpc:// URL as no port and connects to the scheme's default port instead. The code draws that line on purpose, and no test gives a URL with port 0.

## Acceptance criteria

- [x] Each point of the Context is fixed: the test fails when the fault it describes is put in, shown once per point, and passes on the real code. A product fault found on the way is fixed too, measured against curl 8.24.0.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Commit 2e1ae6aa59. Each fault was put in and its test failed, then the code was put back (`git checkout` of the library, `git diff` checked).

- Bytes read: `ReadAndWrite_GoToTheConnection` now compares the buffer.
- Unset members: `Members_OfAGrpcTransfer_...` sets every `ITransferContext` member to a non-default value and asserts so. It found a real fault: `--grpc-proto` did not forward `UploadSizeIsDeclared`, `UserNameGivenEmpty` or `ReceiveBufferSize`. Fixed. No curl measurement: curl has no gRPC.
- END_STREAM, `-H ':path;'` and port 0: one new test each.
- Gates: the library's own run showed one uncovered member, `UnderstoodRequestOptions` (only Composition tests read it); a test now covers it. The whole CI run 52426258089, quality gates included, passed.

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 9b6b3b0c c271975f efc6e1b7.
- 2026-12-28: Doing -> Done. CI run 52429206274 passed
