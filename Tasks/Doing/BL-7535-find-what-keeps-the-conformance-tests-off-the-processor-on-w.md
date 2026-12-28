---
id: BL-7535
title: Find what keeps the Conformance tests off the processor on Windows CI
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Conformance/Harness/Curl.Conformance.UnitLibrary/ThreadPoolSample.cs, Conformance/Harness/Curl.Conformance.UnitLibrary/CaseThreadPoolSampler.cs]
requirement: none
created: 2026-12-28
completed:
---
# BL-7535 — Find what keeps the Conformance tests off the processor on Windows CI

## Goal

The cause of the stalls of `Curl.Conformance.UnitTests` on Windows CI is named and removed, without raising the 20-second case limit.

## Context

test3208 failed in run 52273091222, attempt 1: "curl did not finish within 20 seconds", twice. The same commit passed on attempt 2. Session lane 6 looked into it on 2026-12-28. BL-7071 is an earlier stall of the same process.

**What the runs show.** Of the last 38 finished CI runs with a Windows test job, 4 stalled and stayed green, plus this one:

| Run | Conformance took | It ended after Networking, the last other test process, by |
|---|---|---|
| 52214361612 | 6 m 40 s | 58 s |
| 52222367028 | 4 m 23 s | 60 s |
| 52256631712 | 6 m 15 s | 57 s |
| 52271392062 | 6 m 46 s | 63 s |
| 52273091222, attempt 1 | 6 m 40 s | 56 s |

It normally takes about 2 minutes and ends first. In a stalled run it gets going only once the other test processes have ended. Those keep their usual times (Ssh 19 s, Zstandard 7-8 s, Networking 2 m 19 s), so the machine as a whole is not slow.

**Measured on this computer.** CI's mix of test processes on four processors, four rounds, two of them with `DOTNET_ThreadPool_ForceMinWorkerThreads=1`: Conformance took 4 to 9 minutes and all cases passed. In its idle seconds it used about 0.1 s of processor time a second, as on CI, with 3 to 11 threads in the state Ready: waiting for a processor, not in a call. These processes ran at below-normal priority beside normal ones (`Invoke-HeavyCommand.ps1`), so this reproduces the symptom, not CI's reason for it.

**Ruled out, or made unlikely**

- Blocked pool threads alone: the sampler has a thread of its own and also ran 6 to 11 s late.
- A garbage collection waiting for one thread: that burns a processor (4.1 s of processor time in a 4.5 s hold), and CI showed 0.1 s in 11 s.
- Certificate downloads: the generated certificates name no URL (ADR-1709), and the stand-ins turn downloads off (ADR-1804). test3208 also runs with the peer unverified.
- Memory: the load was 5 GiB of 16 at the last collection.
- A thread or process priority set by this repository's code: there is none outside the lane scripts.
- A search for `.Result`, `.Wait()` and `GetResult()` found no blocking wait in the TLS connect path of the product or the test server.

**Not known.** Why CI's Windows runner gives this one process so little processor time in about one run in eight.

## Acceptance criteria

- [x] A slow case's text, in a passing run too, also names the process's priority class, its threads by state and wait reason, and the whole machine's processor use, so that starved and blocked can be told apart.
- [ ] The cause is named in Notes from such a text, and removed; the 20-second limit is unchanged.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

The next step is in place: the cause is not yet known.

- A case that is late now records the process's priority class, its threads by state and wait reason, its processor time and the whole machine's processor use (`ProcessSchedulingSample`), with samples at 9, 10, 20 and 30 s. A case that passes but ran late writes them as a test warning, so a passing CI run shows them.
- Nothing is sampled while cases finish in time.
- Files beyond `touches`: `ProcessSchedulingSample.cs` (new), `Internals.md`, and the two test files.
- The 20-second limit is unchanged, no retry was added, and `ci.yml` was not changed.
- Criterion 2 stays open until a stall is recorded: look for the warning in the Windows test job's log.

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: d9589109 2d5ad08c c271975f.
