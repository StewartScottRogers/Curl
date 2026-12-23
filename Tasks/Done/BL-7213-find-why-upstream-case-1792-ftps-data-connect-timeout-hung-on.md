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
completed: 2026-12-23
---
# BL-7213 — Find why upstream case 1792 (FTPS data connection connect timeout) hung on Windows CI

## Goal

The cause of the hang is known. If Curl can hang in the FTP data connection's connect phase, it no longer can; if the test server caused it, the harness no longer does.

## Context

CI run 51348431715 (644691fe28), Build and test (windows-latest), step Fast tests: `test1792 [ftps]: FTPS data connection connect timeout includes the 150 wait` failed. Its first attempt ended with `postcheck FAILED: exit code 1`; the second did not finish within 30 seconds. Meanwhile the process used under 1 s of processor time in 18 s and no work item was pending, so it waited rather than ran slowly. The other 4,710 cases passed. The same FTP code passed in CI runs 51324906187, 51329611172, 51330192982 and 51340521061.

Not proven, a place to start: since BL-7143 (5233fd61b0) `FtpDataConnectLimit.Expire` and `FtpConnectPhaseLimit.CancelOncePassed` call `source.Cancel()` while holding a lock, and `Dispose` takes the same lock. A cancellation callback that waits for a thread which is in `Dispose` would wait forever.

## Acceptance criteria

- [x] Notes name the cause with evidence, or say what was ruled out and how many repeats showed no hang.
- [x] If Curl was at fault, a focused unit test that failed before the fix pins it, and the other users of the same pattern from BL-7143 (IMAP, POP3, SMTP, `ParallelRun`) are checked for it.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Read by the coordinator on 2026-12-23, from the log and the code, no reproduction yet:

- The message is the case's own 30-second limit (`CaseHangLimit`), not `curl did not finish within 20 seconds`. `UpstreamCaseRunner.RunCurlAsync` starts curl on its own thread and gives up after 20 seconds whatever curl does, so a hang inside Curl alone should have given that other message. Curl started more than 10 seconds late, or the harness's timer did not run.
- The 10-second sample was taken at 14.9 s. `CaseThreadPoolSampler` waits on a thread of its own, not on the pool, so a thread that has nothing to do with Curl was also held up for 4.9 s.
- Both point to the runner or the test process standing still, not to `FtpDataConnectLimit`. Not proven: nothing in the log says what held it up. The run's test durations match those of the green run 51329611172, so they neither support nor contradict it.

- Second sighting, 2026-12-23: while working BL-7052, one FTPS measurement run on a Windows computer stalled in the control connection's TLS handshake and passed on rerun. The lane suspected machine load and did not confirm it. So the hang may not be the CI runner's alone.

- Case 1792 alone passed 40 of 40 runs on a Windows computer on 2026-12-23, none after a failed first attempt. That does not rule a rare hang out.
Answer for the release, session lane 5, 2026-12-23: **Curl itself can stall in an FTPS transfer, by about 15 seconds past `-m` and `--connect-timeout`, on Windows under `-k`. That is a real defect, reproduced, and its fix is under way. It is not shown to be what stalled case 1792 on CI.**

Proven, by measurement against a loopback FTPS server:

- When the server's certificate names its issuer's URL (`authorityInfoAccess`) and that URL's server does not answer, 0.4.0-preview.30 with `-k -m 2` ends after 18.3 s, and with `-k --connect-timeout 2 -m 20` after 16.0 s. Windows fetches the issuer on the handshake's own thread, where no token reaches. Curl 8.24.0 (LibreSSL) and Windows' own curl 8.23.0 (Schannel) make no fetch under `-k` and end after 2.1 s. The wait ends by itself; it is no endless hang.
- Without `-k`, preview.30 also overruns (15.9 s for `-m 2`), and so does curl's Schannel build (15.6 s, same exit 60). That matches curl and stays.
- A peer that never answers the TLS handshake does not hang Curl: preview.30 with `-k -m 2` ends after 2.3 s.

Read in the code, not tested by a race:

- The lock BL-7143 holds while cancelling cannot deadlock as written: `Dispose` holds it only to set a flag, and a continuation that runs inline may take it again on the same thread. IMAP, POP3 and SMTP hold the same code, and `ParallelRun` takes its lock only after every transfer has ended.

Not proven:

- What stalled case 1792. Its certificate names no URL since BL-7071, so the fetch above is not its cause. Windows can still go to the network from both ends of that handshake (updating its root list), which fits "no processor time, nothing to do", but nothing in the log shows it.
- That the CI runner stood still. The 25-second gap in that job's output is no evidence for it: the green run 51329611172 has a 20-second gap at the same place, and the test durations match.
- What stalled the BL-7052 measurement run. Its output was overwritten by the rerun.

Fix, session lane 5, 2026-12-23, commit `fix(tls): BL-7213 fetch no certificate under -k, so -m and --connect-timeout hold`, ADR-1804:

- Cause of the overrun: under `-k` the Schannel build gave `SslStream` no chain policy, so Windows fetched the issuer the certificate names during the handshake. Both builds now get a policy that downloads nothing and checks no revocation. The harness's TLS server (`TlsServerStream`) no longer fetches either, for its own certificate.
- With the fix built, against the same server: `-k -m 2` ends after 3.2 s and `-k --connect-timeout 2 -m 20` after 3.9 s, with no fetch. Without `-k` nothing changed (17.3 s, as curl's Schannel build overruns too).
- With the old behaviour put back, four tests fail, three of them after 15 to 16 s: `ReadTrustAnchors_InsecureInTheSchannelBuild_...`, `VerifyChain_InsecureAndTheCertificateNamesItsIssuersUrl_...`, `AuthenticateAsClientAsync_InsecureAndTheCertificateNamesItsIssuersUrl_...` and the harness's `AuthenticateAsync_CertificateNamingItsIssuersUrl_FetchesNothing`. All pass with the fix.
- Tests also pin that disposing an FTP limit from its own cancellation callback on the same thread returns, and that a cancelled transfer ends while the control connection's TLS handshake is stalled. They guard BL-7143's lock, which this fix does not touch; they were not run without the fix.
- Gates: 0 failing members in `Curl.Networking.UnitLibrary` and `Curl.Conformance.UnitLibrary`.
- Still not proven: what stalled case 1792 on CI. The fix removes one possible cause (Windows going to the network from either end of that handshake), which was never shown to be the cause.
## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: d706dc76 7f71bfcf c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51396426859 passed
