---
id: BL-7511
title: Fail an extended protocol's upload whose file shrinks during the transfer
priority: Medium
assignee: Claude
pipeline: feature
depends-on: []
touches: [Documentation/Planning/Decisions/ADR-2004-a-download-verifier-judges-the-whole-file-and-dane-asks-its-resolver-through-the-proxy.md, Documentation/Planning/Decisions/README.md, Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/CLAUDE.md, Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/Transfer/IUploadLengthCheckingProtocolHandler.cs, Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/Transfer/RetargetedTransferContext.cs, Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/Transfer/StartLengthUploadStream.cs, Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/Transfer/TransferContextRequests.cs, Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/Transfer/TransferContextSearch.cs, Extended/Abstractions/Curl.Extension.Abstractions.UnitTests/Transfer/StartLengthUploadStreamTests.cs, Extended/Abstractions/Curl.Extension.Abstractions.UnitTests/Transfer/TransferContextSearchTests.cs, Extended/Composition/Curl.Extension.Composition.UnitLibrary/CLAUDE.md, Extended/Composition/Curl.Extension.Composition.UnitLibrary/ExtendedProtocolHandlers.cs, Extended/Composition/Curl.Extension.Composition.UnitLibrary/StartLengthUploadProtocolHandler.cs, Extended/Composition/Curl.Extension.Composition.UnitTests/ExtendedProtocolHandlersTests.cs, Extended/Composition/Curl.Extension.Composition.UnitTests/ShrunkUploadTests.cs, Extended/Composition/Curl.Extension.Composition.UnitTests/StartLengthUploadProtocolHandlerTests.cs, Extended/Protocols/AzureStorage/Curl.Extended.Protocol.AzureStorage.UnitLibrary/CLAUDE.md, Extended/Protocols/AzureStorage/Curl.Extended.Protocol.AzureStorage.UnitLibrary/Client/AzureStorageProtocolHandler.cs, Extended/Protocols/Coap/Curl.Extended.Protocol.Coap.UnitLibrary/Client/CoapProtocolHandler.cs, Extended/Protocols/DnsQuery/Curl.Extended.Protocol.DnsQuery.UnitLibrary/Client/DnsQueryProtocolHandler.cs, Extended/Protocols/GoogleCloudStorage/Curl.Extended.Protocol.GoogleCloudStorage.UnitLibrary/Client/GcsProtocolHandler.cs, Extended/Protocols/Grpc/Curl.Extended.Protocol.Grpc.UnitLibrary/Client/GrpcProtocolHandler.cs, Extended/Protocols/Grpc/Curl.Extended.Protocol.Grpc.UnitTests/Client/FitnessExt278Tests.cs, Extended/Protocols/Plugin/Curl.Extended.Protocol.Plugin.UnitLibrary/CLAUDE.md, Extended/Protocols/Plugin/Curl.Extended.Protocol.Plugin.UnitLibrary/HelperExchange.cs, Extended/Protocols/Plugin/Curl.Extended.Protocol.Plugin.UnitTests/HelperUnreadableUploadTests.cs, Extended/Protocols/S3/Curl.Extended.Protocol.S3.UnitLibrary/Client/S3ProtocolHandler.cs, Extended/Protocols/Smb/Curl.Extended.Protocol.Smb.UnitLibrary/SmbProtocolHandler.cs, Extended/Protocols/SocketIo/Curl.Extended.Protocol.SocketIo.UnitLibrary/SocketIoProtocolHandler.cs, Extended/Protocols/SocketIo/Curl.Extended.Protocol.SocketIo.UnitTests/SocketIoProtocolHandlerTests.cs, Extended/Protocols/Syslog/Curl.Extended.Protocol.Syslog.UnitLibrary/Client/SyslogProtocolHandler.cs, Extended/Protocols/Syslog/Curl.Extended.Protocol.Syslog.UnitTests/Client/SyslogProtocolHandlerTests.cs, Hosts/Curl/Curl.Console.UnitTests/CurlCompositionTests.cs]
requirement: none
created: 2026-12-27
completed: 2026-12-27
---
# BL-7511 — Fail an extended protocol's upload whose file shrinks during the transfer

## Goal

A `-T` file that shrinks during the transfer fails with exit 26 in every extended protocol, as it does over HTTP, and nothing is stored or published.

## Context

Found by session lane 6 on 2026-12-27 beside BL-7478 (EXT-310), which fixed `s3`, `gs`, `az` and `abfs`. These handlers read the upload to the
end of the file and announce the length of what they read. Measured with `memcached`: a 7,000,000-byte file cut to 1,000,000 bytes under
`--limit-rate 1M` is stored as 2,539,520 bytes, `STORED`, exit 0. The other libraries in `touches` read the same way (`upload.CopyToAsync`); they were
read, not run. `smb` is right already. `--tus` and the other resumable uploads send through the HTTP handler, which checks the length; not run either.
`StartLengthUpload` in `Curl.Extension.Abstractions` (ADR-2004) holds an upload to its length at the start: `ReadToEndAsync` replaces the copy,
with the protocol's own exception for exit 26. Look at `plugin`, which passes the bytes on as it reads them, on its own.

## Acceptance criteria

- [x] Each scheme in `touches`, run with a file that shrinks, exits 26 and stores or publishes nothing.
- [x] A file that grows is sent as it was at the start, and `-T -` is read to its end.
- [x] A focused unit test in each changed library pins it.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Done in 2637028fdb, session lane 6, 2026-12-27; ADR-2004. The fault was confirmed before the fix with `ShrunkUploadTests`: 15 schemes took the shortened
  file without complaint; `s3`, `gs`, `az` and `abfs` passed. `mqtt5+ws` reads its upload with the code of `mqtt5`. `syslog` and `plugin` were read, not run, before the fix; each has a test now. `smb` was right, with its own test (BL-7201).
- The check is in one place: `StartLengthUploadProtocolHandler` in the composition gives every extended protocol its `-T` file as a
  `StartLengthUploadStream`, so the protocol libraries themselves needed no check and a new one has it from the start. The unit tests are in Abstractions, Composition and Plugin.
- The message protocols send nothing of a shortened file. A `plugin` helper is ended with its input still open. `syslog` sends each line as a message, so whole lines already sent stay sent.
- `abfs` can still lose the file it replaces when the source shrinks after the first 8 MiB, now always with exit 26. A temporary path and a rename were not used: a SAS for
  that one file does not allow a second path, and the renamed file has the temporary file's owner and access list (ADR-2004).
- Run end to end on Windows with `memcached` and `redis` (a file that shrinks: exit 26, nothing stored) and with `memcached` for one that grows and for `-T -`. The other schemes ran against the tests' stand-in network only.
- The whole gate run and the tests on Windows and Linux passed on GitHub (run 52212735766; its Windows job on a second try, after ws case 2708 timed out on a stalled machine).

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: f63050a0 ff5c7a39 8faa2c02 722cb6df c271975f efc6e1b7.
- 2026-12-27: Doing -> Done. CI run 52225098129 passed
