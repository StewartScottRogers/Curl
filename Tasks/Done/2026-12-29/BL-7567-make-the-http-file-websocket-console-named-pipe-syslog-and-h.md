---
id: BL-7567
title: Make the HTTP file, WebSocket console, named pipe, syslog and HAR tests catch the faults the audit put in
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Extended/Features/HttpFile, Extended/Features/WebSocketRepl, Extended/Features/NamedPipe, Extended/Features/Har, Extended/Protocols/Syslog]
requirement: none
created: 2026-12-28
completed: 2026-12-28
---
# BL-7567 — Make the HTTP file, WebSocket console, named pipe, syslog and HAR tests catch the faults the audit put in

## Goal

Every test named below fails when the behaviour it names is broken.

## Context

From the quality and security auditors of audit 20261228-151006 at cebcce45db, checked against the planted faults by the coordinating session: none of these is planted. The audit files its own findings when it ends; the keys link them to this task.

- **ArgumentsFor_AnAtFileThatIsNotUtf8_FailsWithExit2 never checks the exit code** (High, `Extended/Features/HttpFile/Curl.Extension.HttpFile.UnitTests/FitnessExt257Tests.cs:33`)
  - Key: `quality:Extended/Features/HttpFile/Curl.Extension.HttpFile.UnitTests/FitnessExt257Tests.cs:ArgumentsFor_AnAtFileThatIsNotUtf8_FailsWithExit2:name-lies`
  - The body asserts only failure.Message. The sibling at line 25 asserts (CurlExitCode.FailedInit, message) together. Changing the exit code of this refusal (HttpFileParser.cs:173) would not fail this test.
- **Load_UnreadableFile_FailsWithReadError asserts FailedInit** (Medium, `Extended/Features/HttpFile/Curl.Extension.HttpFile.UnitTests/HttpFileEnvironmentTests.cs:28`)
  - Key: `quality:Extended/Features/HttpFile/Curl.Extension.HttpFile.UnitTests/HttpFileEnvironmentTests.cs:Load_UnreadableFile_FailsWithReadError:name-lies`
  - The name promises ReadError (26); the body asserts Assert.AreEqual(CurlExitCode.FailedInit, failure.ExitCode); (2). The library uses FailedInit for every --http-file refusal, so the name is what misleads.
- **TransportFor_UdpThroughAnHttpProxy_GoesThroughItsTunnel asserts only that a transport exists** (Medium, `Extended/Protocols/Syslog/Curl.Extended.Protocol.Syslog.UnitTests/Client/SyslogProtocolHandlerTests.cs:251`)
  - Key: `quality:Extended/Protocols/Syslog/Curl.Extended.Protocol.Syslog.UnitTests/Client/SyslogProtocolHandlerTests.cs:TransportFor_UdpThroughAnHttpProxy_GoesThroughItsTunnel:weak-assertion`
  - The only assertion is Assert.IsNotNull(SyslogTransportSelection.TransportFor("udp", Services(network), context));. A transport that bypasses the proxy and sends the datagram directly is also not null, so the tunnel the name promises is unchecked.
- **Surviving mutant in Utf8ReaderOver (WebSocketReplExtension.cs:41): byte order mark detection false -> true** (High, `Extended/Features/WebSocketRepl/Curl.Extension.WebSocketRepl.UnitLibrary/WebSocketReplExtension.cs:41`)
  - Key: `quality:Extended/Features/WebSocketRepl/Curl.Extension.WebSocketRepl.UnitLibrary/WebSocketReplExtension.cs:Utf8ReaderOver-false:surviving-mutant`
  - The documentation says the reader decodes as UTF-8 with no byte order mark expected. With the mutant, piped input that starts with a UTF-8 mark loses it, and input that starts with FF FE is decoded as UTF-16, so other bytes go into the text frames sent. FitnessExt154Tests feeds only a plain UTF-8 line.
- **Surviving mutant in OpenAsync (SystemNamedPipeOpener.cs:22): ServerIsLocal(name) && !File.Exists -> ||** (Medium, `Extended/Features/NamedPipe/Curl.Extension.NamedPipe.UnitLibrary/SystemNamedPipeOpener.cs:22`)
  - Key: `quality:Extended/Features/NamedPipe/Curl.Extension.NamedPipe.UnitLibrary/SystemNamedPipeOpener.cs:OpenAsync-and:surviving-mutant`
  - The filter decides whether a connect timeout is reported as 'The named pipe was not found'. With the mutant, a local pipe that exists but is busy is reported as missing. The == mutant in ServerIsLocal at line 36 survived for the same reason: the unit tests use only FakeNamedPipeOpener, the class is excluded from coverage as needing a live pipe, and there is no NamedPipe IntegrationTests project to run it.
- **AF-1060 still reproduces** (`Audit/Findings` on the `audit` branch): Ran the -Site command: the mutant at HarTransferHook.cs:43 survived. The code has moved, so line 43 is now firstDelimiter < 0 -> <= 0 in the same member, Redacted. The expression in the title, at < 0 ? url, is now at line 47, and its mutant was killed in a separate -Site run. What remains is the line 43 mutant.

## Acceptance criteria

- [x] Each point of the Context is fixed: the test fails when the fault it describes is put in, shown once per point, and passes on the real code. A product fault found on the way is fixed too, measured against curl 8.24.0.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes
- Each fault was put in once and its test failed, then the file was restored: both exit codes changed to 26; UDP sent with the direct datagram connector; byte order mark detection set to true; `&&` to `||` and `==` to `!=` in the pipe filter; `firstDelimiter < 0` to `<= 0` (AF-1060).
- The read-failure test was renamed to say exit 2, which is what every `--http-file` refusal gives.
- The pipe filter moved into `SystemNamedPipeOpener.IsMissingLocalPipe`, inside coverage, so a unit test reaches it without a live pipe. NamedPipe gate: 0 failing members. No product fault found.
- GitHub CI run 52424821499 passed (build, fast tests, quality gates).

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 9b6b3b0c c271975f efc6e1b7.
- 2026-12-28: Doing -> Done. CI run 52428110808 passed
