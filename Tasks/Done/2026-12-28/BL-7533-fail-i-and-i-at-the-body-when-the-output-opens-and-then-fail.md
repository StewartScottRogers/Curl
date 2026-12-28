---
id: BL-7533
title: Fail -i and -I at the body when the output opens and then fails, as curl does
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Hosts/Curl/Curl.Console.UnitTests/DeferredOutputFileStreamTests.cs, Hosts/Curl/Curl.Console.UnitTests/FullStream.cs, Hosts/Curl/Curl.Console.UnitTests/IncludedHeaderLinesToAFullOutputTests.cs, Hosts/Curl/Curl.Console.UnitTests/OutputFailureTransferEventsTests.cs, Hosts/Curl/Curl.Console.UnitTests/OutputFileOpenFailureTransferEventsTests.cs, Hosts/Curl/Curl.Console.UnitTests/TransferEventWarningTests.cs, Hosts/Curl/Curl.Console/CurlCommandRunner.OutputFileTransfer.cs, Hosts/Curl/Curl.Console/CurlCommandRunner.StandardOutputTransfer.cs, Hosts/Curl/Curl.Console/CurlCommandRunner.TransferEvents.cs, Hosts/Curl/Curl.Console/DeferredOutputFileStream.cs, Hosts/Curl/Curl.Console/FailedOutputStdioBuffer.cs, Hosts/Curl/Curl.Console/FlushEachWriteStream.cs, Hosts/Curl/Curl.Console/Internals.md, Hosts/Curl/Curl.Console/OutputFailureTransferEvents.cs, Hosts/Curl/Curl.Console/OutputFileOpenFailureTransferEvents.cs, Hosts/Curl/Curl.Console/RunningTransferState.cs, Hosts/Curl/Curl.Console/StandardOutputFailureDeferringStream.cs, Transfer/Engine/Curl.Engine.UnitLibrary/IncludedHeaderLineStream.cs, Transfer/Engine/Curl.Engine.UnitLibrary/TransferContextFactory.cs, Transfer/Engine/Curl.Engine.UnitTests/IncludedHeaderLineStreamTests.cs, Transfer/Engine/Curl.Engine.UnitTests/TransferContextFactoryConnectReplyHeadTests.cs]
requirement: none
created: 2026-12-28
completed: 2026-12-28
---
# BL-7533 — Fail -i and -I at the body when the output opens and then fails, as curl does

## Goal

With `-i` or `-I`, an output that opens and then fails, such as a full disk, ends as in curl 8.24.0: the whole head is shown and counted, and the failure comes at the body or the close.

## Context

Found by session lane 6 on 2026-12-28 during BL-7419, measured with curl 8.24.0 on Linux. Curl fails at the first header line it cannot write.

`-w '%{http_code} %{size_header} %{num_headers} %{exitcode} %{size_download}'`:

- `-i -o /dev/full` on a 200: curl prints `200 46 2 23 2`.
- `-i -o /dev/full` on a 302: curl prints `302 55 2 23 0`.
- With `-N` the body write fails: `client returned ERROR on write of 2 bytes`.
- Without `-N` the close fails: `curl: (23) Failed writing body`, and `%{errormsg}` is `Failed writing received data to disk/application`.

Idea: mark the header writes that go to the body output in `TransferContextFactory.HeaderOutputOf`, and let `DeferredOutputFileStream` and `StandardOutputFailureDeferringStream` remember a failed head write in place of throwing. An output that cannot be opened (`-o` into a missing folder) fails at the first line in curl as well and is already equal: keep it so.

## Acceptance criteria

- [x] Each case in Context is measured again on the current branch, and equals curl 8.24.0's, or the difference is explained in Notes.
- [x] `-i -o` into a missing folder still prints `200 0 0 23` for code, header bytes, header count and exit code.
- [x] A focused, deterministic and platform-neutral unit test in the changed library's own `.UnitTests` project pins the fix (ADR-0482).
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Done in 334be5a67d, session lane 6, 2026-12-28.
- Cause: the body output did not know which writes were header lines, so a refused one ended the transfer. `IncludedHeaderLineStream` now marks them for `http`, `https`, `rtsp` and `file`, and `FailedOutputStdioBuffer` answers each write to a failed output as curl's stdio buffer does, for the `-o` file and standard output alike.
- Also fixed on the way: a short body after a lost header line succeeds and the close fails; `-N` fails the body write with `client returned ERROR on write of N bytes` and a download size of 0; `returned M` for an `-o` file is the room the buffer had left.
- Measured 2026-12-28 on Linux, 132 command lines with `-i`, `-I`, `-N`, `-L`, `-D`, `-OJ` and `--retry` to `/dev/full` and an 8 KB disk. The reference is Debian's build of curl 8.24.0-rc2, a glibc build as ADR-2014 asks. 117 are equal, every case of Context among them, and `-i -o` into a missing folder still prints `200 0 0 23`.
- The 15 that differ all have a body of 5,000 bytes. In 14, curl passes the body on in the pieces the network delivers (1371, 3464 or 4884 bytes, changing from run to run) and Curl in one piece of 5,000. In the last, `-i -o` on the 8 KB disk, curl's buffer hides the full disk until the close and Curl, which writes each piece through at once, sees it at the write. All end with exit 23.
- `curlimages/curl` is a musl build and says `returned 0` where glibc gives the room left.
- Windows has no `/dev/full`; there only the unit tests cover this.
- The whole gate run and the tests on Windows and Linux passed on GitHub (run 52304177131), before the last three rebases; the solution build and the tests of the changed areas passed on Windows after the second; the third brought nothing into the changed projects.

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 40b39355 0176a918 d85d3d1d c271975f.
- 2026-12-28: Doing -> Done. CI run 52316868630 passed
