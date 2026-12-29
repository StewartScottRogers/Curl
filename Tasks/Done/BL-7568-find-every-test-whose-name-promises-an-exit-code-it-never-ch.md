---
id: BL-7568
title: Find every test whose name promises an exit code it never checks
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Conformance/LibTest/Curl.Conformance.LibTest.UnitTests/Lib2308To2504Tests.cs, Extended/Protocols/Smb/Curl.Extended.Protocol.Smb.UnitTests/SmbAdversarialTests.cs, Extended/Protocols/Smb/Curl.Extended.Protocol.Smb.UnitTests/SmbMessageReaderTests.cs, Hosts/Api/Curl.Api.UnitTests/Readme/ReadmeTests.cs, Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitTests/FitnessStd543Tests.cs, Original/Protocols/Rtsp/Curl.Original.Protocol.Rtsp.UnitTests/RtspReplyHeaderLineTests.cs, Original/Protocols/Ssh/Curl.Original.Protocol.Ssh.UnitTests/SshProtocolHandlerAdversarialTests.cs, Wire/Quic/Curl.Quic.UnitTests/QuicConnectionTests.cs]
requirement: none
created: 2026-12-28
completed: 2026-12-28
---
# BL-7568 — Find every test whose name promises an exit code it never checks

## Goal

Every test named below fails when the behaviour it names is broken.

## Context

From the quality and security auditors of audit 20261228-151006 at cebcce45db, checked against the planted faults by the coordinating session: none of these is planted. The audit files its own findings when it ends; the keys link them to this task.

- **ExecuteAsync_SizeFromTheOpeningReply_WritesItAllAndFailsWith18 never checks the exit code** (High, `Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitTests/FitnessStd543Tests.cs:38`)
  - Key: `quality:Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitTests/FitnessStd543Tests.cs:ExecuteAsync_SizeFromTheOpeningReply_WritesItAllAndFailsWith18:name-lies`
  - The body asserts run.Result.ErrorMessage and run.OutputText only. The promised 18 (CurlExitCode.PartialFile) is not asserted, though the sibling test above compares the whole TransferResult.Failure(CurlExitCode.PartialFile, ...).
- **Lib2414_WakesPerformsAndPolls checks only that it polled** (Medium, `Conformance/LibTest/Curl.Conformance.LibTest.UnitTests/Lib2308To2504Tests.cs:602`)
  - Key: `quality:Conformance/LibTest/Curl.Conformance.LibTest.UnitTests/Lib2308To2504Tests.cs:Lib2414_WakesPerformsAndPolls:name-lies`
  - The body asserts Assert.AreEqual(0, result.ExitCode); and Assert.IsTrue(polled);. Lib2414.TestAsync calls multi.Wakeup() and multi.PerformAsync() before the poll and discards their codes, so deleting either call would pass, although the wakeup is the point of the upstream program.

## Acceptance criteria

- [x] Each point of the Context is fixed: the test fails when the fault it describes is put in, shown once per point, and passes on the real code. A product fault found on the way is fixed too, measured against curl 8.24.0.
- [x] All `*.UnitTests` projects are searched for the same pattern (a name with Exit, Exits, FailsWith or RefusedWith and a number or an error, and no assertion on the exit code). Each hit in a project no other lane's task touches is fixed; the others are listed in Notes with file and line.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Done in f2318816d6, session lane 6, 2026-12-28. Only tests changed; no fault in Curl was found.
- Fixed, each shown to fail with the fault put in and to pass on the real code:
  - `FitnessStd543Tests` (Ftp), the first named point: compares the whole result, exit 18 included.
  - `Lib2414_WakesPerformsAndPolls`, the second: pins one wakeup before the perform and the poll. It fails without the wakeup and without the perform.
  - `QuicConnectionTests` `..._FailsWithRecvError`; `SmbMessageReaderTests` `..._FailsAsAReceiveError`; `SmbAdversarialTests` `..._IsRefusedAsTooLarge`; `RtspReplyHeaderLineTests` `..._FailsAsWeird`: only the message or the exception type was checked, now the exit code too.
  - `SshProtocolHandlerAdversarialTests` `..._EveryOneFailsTheSame`: checked only that the eight results are equal, now also that they fail with exit 2.
  - `ReadmeTests` `Sample_Cancel_FailedTransfer_IsCaughtAsCurlException`: checked only the disposal, now the line the sample prints.
- The search: a throwaway C# script over the 6341 files and 39456 tests of the `*.UnitTests` projects, `Audit/` and `Gap/` left out. It compares the number or `CurlExitCode` name in the test's name with what its assertions reach; the `Diagnostics` lines log and do not count. What it could not decide was read by hand.
- What it can miss: it follows helpers in the test's own file and helpers named like checks. Names that say only "Fails" or "Refuses" were judged by their listed assertions, not one by one in full.
- Hits in projects other lanes work in, not edited here and sent to the coordinator (lines as of 92528a3ec4):
  - `Curl.Cli.UnitTests/QueryUrlTests.cs:87`: ReadError is only logged.
  - `Curl.Core.UnitTests/RedirectFollowerTests.cs:1388`: exit 1 not asserted.
  - `Curl.Networking.UnitTests/Pkcs12HandBuiltKeyTests.cs:175`: exit 58 not asserted.
  - `Curl.Extension.HttpFile.UnitTests/FitnessExt257Tests.cs:33`: exit 2 not asserted. `HttpFileEnvironmentTests.cs:28`: named ReadError, asserts FailedInit. BL-7567 has since changed both files.
  - Weaker, message asserted and exit code not, all `Curl.Networking.UnitTests`: `TcpConnectorTests.ProxyAuth.cs:225`, `TcpConnectorTests.ProxyAnyAuthSecondScheme.cs:42`, `TcpConnectorTests.ProxyDigestStale.cs:102`, `ServerCertificateVerificationTests.ChainOutranksName.cs:48`.
- Left as they are: `ConnectToMappingsTests.cs:191` names the exit 49 message, and its result holds no exit code; `EasyReadWriteCallbackSettersTests.cs:152` promises the zero it asserts.
- Checks: solution build clean, 72363 fast tests in 118 projects passed. Gates not measured: no library changed. No GitHub check: only tests changed.

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 9b6b3b0c 199340ef c271975f efc6e1b7.
- 2026-12-28: Doing -> Done. CI run 52429206274 passed
