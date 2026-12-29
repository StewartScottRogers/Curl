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
completed: 2026-12-29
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
- [x] The cause is named in Notes from such a text, and removed; the 20-second limit is unchanged.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

The next step is in place: the cause is not yet known.

- A case that is late now records the process's priority class, its threads by state and wait reason, its processor time and the whole machine's processor use (`ProcessSchedulingSample`), with samples at 9, 10, 20 and 30 s. A case that passes but ran late writes them as a test warning, so a passing CI run shows them.
- Nothing is sampled while cases finish in time.
- Files beyond `touches`: `ProcessSchedulingSample.cs` (new), `Internals.md`, and the two test files.
- The 20-second limit is unchanged, no retry was added, and `ci.yml` was not changed.
- Criterion 2 stays open until a stall is recorded: look for the warning in the Windows test job's log.

### Cause found 2026-12-29 (lane 2)

**The cause.** The whole-solution `dotnet test` in `ci.yml` runs its test processes at two different priorities.
GitHub's Windows runner runs a job's steps at BelowNormal, so the step's shell and `dotnet test` itself are
BelowNormal, and so are the test hosts of the projects that `dotnet test`'s own MSBuild node runs. The other MSBuild
nodes it starts (`/nodemode:1 ... /low:false`) set their own priority to Normal, and their test hosts inherit Normal.
When the Normal processes fill the 4 processors, a BelowNormal one gets almost no time. Conformance stalls when it
lands on the main node.

**Evidence.**

- The recorded stall (run 52556395939, job 162611865512, test1565): `priority BelowNormal`, processor time still at
  46.6 s from 16.3 s to 20 s, up to 16 threads Ready, the readable processes using 99 % of 4 processors.
- A process list taken on a Windows runner (temporary probe on the lane-check branch, run 52567736186, job
  162651393128): `Runner.Worker`, the step's `pwsh` and `dotnet test` BelowNormal; three child MSBuild nodes Normal;
  their `dotnet` and `testhost` processes Normal; the main node's `dotnet` and `testhost` processes BelowNormal, at
  the same time. In that run Conformance was Normal.

**The fix, in `ci.yml` (a guard file, so it goes through the `audit` branch).** Run the whole job step at Normal, so
every test process has the same priority. Replace

```yaml
      - name: Fast tests
        run: dotnet test -c Release --no-build --filter "TestCategory!=Integration"
```

with

```yaml
      # GitHub's Windows runner starts a step BelowNormal, while dotnet test's child MSBuild nodes set
      # themselves Normal; a test process left BelowNormal is starved by its neighbours (BL-7535).
      - name: Fast tests
        shell: pwsh
        run: |
          if ($IsWindows) { [Diagnostics.Process]::GetCurrentProcess().PriorityClass = 'Normal' }
          dotnet test -c Release --no-build --filter "TestCategory!=Integration"
```

Not tried on a runner: `ci.yml` was not edited, on the lane-check branch either. After the change, a late case's text
must no longer say BelowNormal. The quality shards test one project per `dotnet test`, so they do not mix priorities.
`integration.yml` runs the whole solution the same way; it has had no stall reported.

### Fix landed 2026-12-29

The `ci.yml` change above is on `master` (pull request 531, merge `0ed8db6e05`) and in `work/dark-factory` (`825ed6e8fe`).
Its own CI run (52573095928, head `c2cc904487`) ran the Windows `Fast tests` step under `pwsh`. A case that was late there
wrote `priority Normal` in all three of its samples, reached 10.0 s and passed; `Curl.Conformance.UnitTests` had 4,725 passed
and none failed. So the low priority is gone; a case can still be slow on a busy runner. The 20-second limit is unchanged.
## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: d9589109 2d5ad08c c271975f.
- 2026-12-29: Doing -> Done. CI run 52584910887 passed
