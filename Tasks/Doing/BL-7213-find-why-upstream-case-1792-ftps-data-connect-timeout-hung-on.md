---
id: BL-7213
title: Find why upstream case 1792 (FTPS data connection connect timeout) hung on Windows CI
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary/FtpDataConnectLimit.cs, Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary/FtpConnectPhaseLimit.cs, Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary/FtpSession.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7213 — Find why upstream case 1792 (FTPS data connection connect timeout) hung on Windows CI

## Goal

The cause of the hang is known. If Curl can hang in the FTP data connection's connect phase, it no longer can; if the test server caused it, the harness no longer does.

## Context

CI run 51348431715 (644691fe28), Build and test (windows-latest), step Fast tests: `test1792 [ftps]: FTPS data connection connect timeout includes the 150 wait` failed. Its first attempt ended with `postcheck FAILED: exit code 1`; the second did not finish within 30 seconds. Meanwhile the process used under 1 s of processor time in 18 s and no work item was pending, so it waited rather than ran slowly. The other 4,710 cases passed. The same FTP code passed in CI runs 51324906187, 51329611172, 51330192982 and 51340521061.

Not proven, a place to start: since BL-7143 (5233fd61b0) `FtpDataConnectLimit.Expire` and `FtpConnectPhaseLimit.CancelOncePassed` call `source.Cancel()` while holding a lock, and `Dispose` takes the same lock. A cancellation callback that waits for a thread which is in `Dispose` would wait forever.

## Acceptance criteria

- [ ] Notes name the cause with evidence, or say what was ruled out and how many repeats showed no hang.
- [ ] If Curl was at fault, a focused unit test that failed before the fix pins it, and the other users of the same pattern from BL-7143 (IMAP, POP3, SMTP, `ParallelRun`) are checked for it.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Read by the coordinator on 2026-12-23, from the log and the code, no reproduction yet:

- The message is the case's own 30-second limit (`CaseHangLimit`), not `curl did not finish within 20 seconds`. `UpstreamCaseRunner.RunCurlAsync` starts curl on its own thread and gives up after 20 seconds whatever curl does, so a hang inside Curl alone should have given that other message. Curl started more than 10 seconds late, or the harness's timer did not run.
- The 10-second sample was taken at 14.9 s. `CaseThreadPoolSampler` waits on a thread of its own, not on the pool, so a thread that has nothing to do with Curl was also held up for 4.9 s.
- Both point to the runner or the test process standing still, not to `FtpDataConnectLimit`. Not proven: nothing in the log says what held it up. The run's test durations match those of the green run 51329611172, so they neither support nor contradict it.

- Second sighting, 2026-12-23: while working BL-7052, one FTPS measurement run on a Windows computer stalled in the control connection's TLS handshake and passed on rerun. The lane suspected machine load and did not confirm it. So the hang may not be the CI runner's alone.

- Case 1792 alone passed 40 of 40 runs on a Windows computer on 2026-12-23, none after a failed first attempt. That does not rule a rare hang out.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: d706dc76 7f71bfcf c271975f efc6e1b7.
