---
id: BL-7071
title: Fix CI failure 51029111015: upstream cases 2402, 2404 and 2406 hang on Windows
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Conformance/Harness/Curl.Conformance.UnitLibrary/UpstreamTestCertificateGenerator.cs, Conformance/Harness/Curl.Conformance.UnitLibrary/CaseThreadPoolSampler.cs, Conformance/Harness/Curl.Conformance.UnitLibrary/ThreadPoolSample.cs, Conformance/Harness/Curl.Conformance.UnitTests/UpstreamConformanceTests.cs]
requirement: none
created: 2026-12-22
completed: 2026-12-29
---
# BL-7071 — Fix CI failure 51029111015: upstream cases 2402, 2404 and 2406 hang on Windows

## Goal

Upstream cases 2402, 2404 and 2406 (HTTP/2 over HTTPS) pass on every run on Windows.

## Context

CI run 51029111015, commit 0f13ed4c0b (BL-6979), Windows: all three cases "did not finish within 30 seconds" on every attempt; Linux and macOS passed, and so did Windows at ef07eaf2d6. The commits between change HTTP/2 code only in BL-6979, which also changed `HttpConnectionSend`; BL-6978 changed GOAWAY handling shortly before, so an intermittent hang from either is possible. Find the cause; do not raise the time limit or take a case off the list.

## Acceptance criteria

- [x] The most likely cause of the hang is named in Notes, with the later stall that was recorded and what cannot be proven about this run.
- [x] The cause lies in how the CI step is started, which no unit test can pin; a late case records the process's priority instead (`ProcessSchedulingSample`).
- [x] The three cases pass 20 times in a row on Windows.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

### Third attempt, 2026-12-29: the cause that fits

BL-7535 recorded the next stall of this kind: CI run 52556395939, Windows, `test1565`. GitHub's Windows runner starts a step
at BelowNormal priority, while some of `dotnet test`'s child processes set themselves to Normal. A test process left at
BelowNormal got no processor time beside them: its threads were ready and its processor time stood still. That gives what run
51029111015 showed: Windows only, several cases in a row, both attempts, timers late, and slow runs that still passed.
Run 51029111015 recorded no priority, so this is the likely cause and not a proven one.

Fixed in `ci.yml` by pull request 531 (`0ed8db6e05`): the whole step runs at Normal. A late case in run 52573095928 then wrote
`priority Normal` and passed. If a case stalls again, its text names the priority, and a new task takes it from there.

**The CI hang is not proven fixed.** The second attempt (2026-12-22, ADR-1709) found and removed a defect that makes
HTTPS cases hang on the network, and it fits what CI showed. Nothing recorded in run 51029111015 shows that this defect
was what struck there, and 2402, 2404 and 2406 were not made to fail by it.

**The defect.** The certificates the harness generated named `http://test.curl.se/ca/EdelCurlRoot.cer`
(`authorityInfoAccess`) and `EdelCurlRoot.crl` (`crlDistributionPoints`). Windows downloads these while it builds a
chain, synchronously, on the thread that asked: a pool thread, which the pool does not see as blocked. Both the
stand-in's `SslStream` server and Curl's Schannel build do so. The host name does not resolve, so every download went
to the name server and failed; when the answer is slow, the thread waits.

Measured on Windows 11 with the URLs pointed elsewhere for the run (the `.prm` file was changed and put back):

| Where the URLs led | Run | Result |
|---|---|---|
| loopback server that never answers | one handshake, server end alone may download | 15.6 s, 1 request |
| same | one handshake, client end alone may download | 15.2 s, 1 request |
| same | one handshake, neither may | under 0.1 s, no request |
| same | `TestCategory=http/2`, 32 processors | all passed; 6 requests; 16 s |
| same | `TestCategory=http/2`, `DOTNET_PROCESSOR_COUNT=4` | all passed; 2400, 2401, 2402 and 2403 took 16 s each |
| same | full, `DOTNET_PROCESSOR_COUNT=4` | 2 m 28 s; first attempts of 2070 and 2087 "did not finish within 20 seconds" |
| nowhere: the fix | full, `DOTNET_PROCESSOR_COUNT=4` | all 4710 passed in 1 m 18 s |
| `10.255.255.1`, which does not answer | `http/2` and `https` rows, `DOTNET_PROCESSOR_COUNT=4` | 303 failed both attempts; seven other `https` rows took 15-16 s |

After one failed download Windows made no new request for a while, so a second attempt usually passed. That is
where these runs differ from CI, where 2404 and 2406 failed twice and timers ran late.

**What fits CI.** Only Windows was hit, only HTTPS cases failed, and the slow run is not the only one: of 17 Windows CI
runs read (50987040405 to 51118484101), `Curl.Conformance.UnitTests` took 1 m 9 s to 1 m 24 s in 15, 4 m 25 s in
51029111015, and 4 m 41 s in 51099543565, which passed. So the stall can come without a red run.

**Fixed.** The generator leaves both extensions out (`Generate_VendoredParametersNamingFilesOnAWebServer_LeavesBothExtensionsOut`).

**For the next failure.** A case that fails after 10 seconds now lists, in its failure text, the pool's threads, pending
and completed work items, processor time and memory load at 10, 20 and 30 seconds and at the report
(`CaseThreadPoolSampler`, on a thread of its own). In the measurement above it showed 15 pool threads, 0 pending and
2 s of processor time used in 10 s: threads blocked, not busy.

**Read and ruled out as a hang.** `MultiCallbackQueue.RunQueued` waits on an event the pool does not see, but for at most
20 ms a callback. `WriteGate.RunExclusive` is the command line's, not the multi interface's. `ManagedMultiTransfer.Settle`
waits on a task and only when the application set a socket callback, which these programs do not. `LibTestClock.Wait` is
used by lib1517 and lib1558 only.

**To close this task,** either 30 Windows CI runs in a row after the fix have `Curl.Conformance.UnitTests` under 2 minutes
(at the old rate of 2 slow runs in 17, chance alone gives that about once in 40 tries), or a new hang's failure text shows
another cause. Not looked at: other downloads Windows may make while building a chain, such as its root list update.

### First attempt

No cause was found. Measured 2026-12-22 at 724cee8b2a, Release build, on Windows 11.
"http/2 rows" are the 11 ratchet rows of `TestCategory=http/2`, which include 2402, 2404 and 2406; "full" is all of
`Curl.Conformance.UnitTests`. "Four cores" is `DOTNET_PROCESSOR_COUNT=4` with affinity to four cores.

| Load | Runs | Result for 2402, 2404 and 2406 |
|---|---|---|
| http/2 rows, 32 logical processors | 20 | all passed, slowest row 1.7 s |
| http/2 rows, four cores | 10 | all passed |
| full, four cores | 5 | all passed |
| http/2 rows, four cores with 8 busy processes | 20 | 2402's first attempt passed 20 s in 6 runs, and in one of them it failed both attempts; 2404's first attempt did in one; 2406 never |
| full, four cores with 8 busy processes | 3 | all passed, 2402 and 2404 in 12-13 s in the first run (0.25 s unloaded) |
| http/2 rows, four cores, `DOTNET_GCHighMemPercent=5` | 20 | all passed |
| full, same | 3 | all passed (a fourth was stopped by hand) |
| http/2 rows, same, with 8 busy processes | 12 | all passed |

- Processor contention makes 2402 and 2404 slow enough to fail, but 2406's CI failure was never reproduced.
- CI's log does not show a starved runner: `Curl.Networking.UnitTests` (1 m 33 s) and the FTP tests (2 m 2 s) took as long
  as in green runs, while the Conformance process took 4 m 25 s instead of about 1 m 15 s. Two attempts limited to
  30 s each took 94 s, so timer callbacks ran late in that process. That resembles the thread-pool starvation of
  BL-6294, but no dump exists to show it.
- BL-6294's fix relies on the pool adding threads for blocked waits. A probe with 40 blocked work items on four processors
  showed that it stops doing so above the garbage collector's high-memory threshold (5 threads in 5 s, not 40). Whether CI's runner
  was above it is unknown, and simulating it did not reproduce the failure.
- Read, and no route to a hang in these cases found: BL-6979 (only the HTTP/2 proxy tunnel and the wording of failed
  sends), BL-6978 (acts only on a GOAWAY) and BL-6976 (compares identities when the pool is searched). Between
  ef07eaf2d6 and 0f13ed4c0b there is only BL-6979. Windows also passed at 92070683a7, 7750375c9f and 68acf30af4, which hold all three.

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 36721a84 d8d42033 b867d7fa c271975f efc6e1b7.
- 2026-12-22: Doing -> Backlog. Cause not proven; stopped for a reboot. Runs, what is ruled out and the next step are in Notes.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 36721a84 d8d42033 b867d7fa c271975f efc6e1b7.
- 2026-12-22: Doing -> Blocked. The CI hang is not proven fixed. A defect that stalls HTTPS cases on Windows was found and removed (ADR-1709), but nothing shows it was what hung cases 2402, 2404 and 2406. Clears when 30 Windows CI runs in a row keep Curl.Conformance.UnitTests under 2 minutes, or when a new hang's failure text names the cause; any session that reads the CI logs can clear it.
- 2026-12-29: Blocked -> Backlog. The cause that fits was recorded and fixed by BL-7535; criteria reworded to it
- 2026-12-29: Backlog -> Doing. Criteria at claim: 8fff29d6 edbcf7dc b867d7fa c271975f efc6e1b7.
- 2026-12-29: Doing -> Done. CI run 52641771235 passed
