---
id: BL-6299
title: A multi-driven transfer never waits on the thread pool starvation check when memory load is high
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Engine.UnitLibrary/MultiCallbackQueue.cs, Curl.Engine.UnitTests/MultiCallbackQueueTests.cs, Curl.Console/Curl.Console.csproj, Curl.Console.UnitTests/HostRuntimeConfigTests.cs, Curl.Mcp/Curl.Mcp.csproj, Curl.Mcp.UnitTests/HostRuntimeConfigTests.cs, Libcurl/README.md, Curl.Api/README.md, Documentation/Planning/Decisions/ADR-1539-curl-hosts-let-the-thread-pool-compensate-blocked-waits-at-any-memory-load.md, Documentation/Planning/Decisions/README.md]
requirement: none
created: 2026-12-03
completed: 2026-12-03
---
# BL-6299 — A multi-driven transfer never waits on the thread pool starvation check when memory load is high

## Goal

A transfer driven through `MultiCallbackQueue` makes progress at once, whatever the machine's memory load. It never waits on the thread pool's half-second starvation check for a thread.

## Context

BL-6294 changed the queued callback's wait to a task wait, so the pool injects a thread at once for a blocked caller (reason `CooperativeBlocking`). BL-6298 measured this on 2026-12-03 at 97% memory load. At that load the runtime stops cooperative-blocking injection, so only the starvation check adds threads: 44 of 48 callers started in 30 s. With `System.Threading.ThreadPool.Blocking.IgnoreMemoryUsage` set, all 48 started in 0.02 s. Tests set that switch in `Curl.Engine.UnitTests.csproj`. Production does not, and programs that host `Libcurl` own their runtime config, so a switch in `Curl.Console` alone does not fix it.

Pick the fix: drive queued callbacks so a blocked caller never needs a pool thread (for example a dedicated thread, or making the caller path asynchronous end to end), or set the switch where Curl owns the host and document the limit for `Libcurl` hosts. Record the decision in Notes, marked "Decided by Claude under Stewart's delegation".

## Acceptance criteria

- [x] A unit test shows the old behaviour fails at high memory load (or with the switch forced off) and the fix passes, with no wall-clock limit beyond a hang guard. Notes record both runs.
- [x] The decision and its reach (`Curl.Console`, `Curl.Api`, `Libcurl` hosts) are recorded in Notes.
- [x] `dotnet build` is clean, the Engine fast tests are green, and `Measure-CodeQuality.ps1 -Library Curl.Engine.UnitLibrary` shows 0 failing members.

## Notes

**Decision (Decided by Claude under Stewart's delegation; ADR-1539).** The hosts Curl owns set
`System.Threading.ThreadPool.Blocking.IgnoreMemoryUsage=true` as a `RuntimeHostConfigurationOption`. These are
`Curl.Console` (`curl`) and `Curl.Mcp` (`curl-mcp`, which runs curl in process through `InProcessCurl`). Programs
that host `Libcurl` or `Curl.Api` own their runtime configuration, so `Libcurl/README.md` ("Set the thread pool switch
in your program") and `Curl.Api/README.md` ("Run concurrent transfers") tell them to set it. `MultiCallbackQueue`
itself is unchanged.

**Reach.**
- `Curl.Console`: covered. The switch is in `curl.runtimeconfig.json`, and native AOT compiles it in.
- `Curl.Mcp`: covered the same way.
- `Curl.Api` and `Libcurl` hosts: documented, not enforced. They stall at high memory load unless they set the switch.

**Rejected: raising `ThreadPool.SetMinThreads` per blocked pool-thread caller.** I tried it first, and it is not
committed. It changes a process-wide setting in every Libcurl or Curl.Api program. In standalone console probes it
started all 48 blocked callers in 22-645 ms. In the test host it was unreliable: the minimum was raised (32 to 80),
but the 30 s hang guard expired in 2 of 6 runs at 99% memory load. I think a raised minimum does not start threads
while the runtime already counts a thread blocked in a task wait, but I have not confirmed that.

**Native AOT.** I checked with a small native-AOT probe published (win-x64) with the same item, not with `curl.exe`
itself; publishing curl AOT at 98% memory load was not attempted.
- The SDK passes every `RuntimeHostConfigurationOption` to ILC as `--runtimeknob` (seen in the probe's `.ilc.rsp`:
  `--runtimeknob:System.Threading.ThreadPool.Blocking.IgnoreMemoryUsage=true`). The binary needs no
  `.runtimeconfig.json`, and `AppContext.GetData`/`TryGetSwitch` returned `true` in the published probe.
- On Windows the SDK publishes AOT with `System.Threading.ThreadPool.UseWindowsThreadPool=true` (the same rsp), so the
  AOT `curl.exe` on Windows uses the Windows thread pool, which this switch does not affect. In that probe, 48 callers
  blocked on a task started in 23-190 ms with or without the switch.
- On Linux and macOS AOT uses the portable pool, where the switch applies. A JIT-run `curl` (the .NET tool package)
  reads it from `curl.runtimeconfig.json`.

**Tests pinning the switch.** `HostRuntimeConfigTests.RuntimeConfig_Built_LetsThePoolAddThreadsForBlockedWaitsAtAnyMemoryLoad`
is in `Curl.Console.UnitTests` and in `Curl.Mcp.UnitTests`. Each reads the host's built `curl.runtimeconfig.json` or
`Curl.Mcp.runtimeconfig.json` from the test output and asserts the switch is `true`.

**Old behaviour fails, fix passes.** I ran BL-6298's
`Run_MoreCallersOnThePoolThanItHasThreads_ThePoolAddsThreadsBecauseItSeesThemBlockedAndThePerformRunsEach` in the
Engine test host, with only the switch in `Curl.Engine.UnitTests.csproj` changed. Its only time limit is the 30 s hang
guard.
- Switch forced off (`Value="false"`, local and not committed), memory load 96.3%, 08:39 and 08:39:47 Arizona: failed
  twice, each at the 30 s hang guard with "only 31 of 48 callers were blocked in the queue at once".
- Switch on (as committed), memory load 99.1%, 08:43 and 08:43:54: passed twice, in 2 s and 511 ms.

**Verification.**
- Whole-solution `dotnet build Curl.slnx`: 0 warnings, 0 errors.
- `Measure-CodeQuality.ps1 -Library Curl.Engine.UnitLibrary` ran the fast tests of the 16 test projects that reach
  the engine, one at a time, all green:
  - Engine 3,412 passed, 7 skipped.
  - Console 3,630 passed, 41 skipped.
  - Mcp 666 passed.
  - Libcurl 1,583 passed, 1 skipped.
  - Api 1,040 passed, 2 skipped.
  - Conformance 4,473 passed, 97 skipped.
  - The other 10 projects passed with 0 failures.
- `Curl.Engine.UnitLibrary`: 100% line, 100% branch, 2,086 members, 0 failing, worst CRAP 10. No engine code changed.

## Log

- 2026-12-03: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: dbdc7c0a 5a3a0b2e 0db37419.
- 2026-12-03: Doing -> Done. curl and curl-mcp set the thread pool's IgnoreMemoryUsage switch, pinned by tests; Libcurl and Curl.Api hosts are told to set it (ADR-1539)
