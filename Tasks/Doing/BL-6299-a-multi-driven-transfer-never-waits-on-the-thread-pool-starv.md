---
id: BL-6299
title: A multi-driven transfer never waits on the thread pool starvation check when memory load is high
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Engine.UnitLibrary/MultiCallbackQueue.cs, Curl.Engine.UnitTests/MultiCallbackQueueTests.cs]
requirement: none
created: 2026-12-03
completed:
---
# BL-6299 — A multi-driven transfer never waits on the thread pool starvation check when memory load is high

## Goal

A transfer driven through `MultiCallbackQueue` makes progress at once, whatever the machine's memory load. It never waits on the thread pool's half-second starvation check for a thread.

## Context

BL-6294 changed the queued callback's wait to a task wait, so the pool injects a thread at once for a blocked caller (reason `CooperativeBlocking`). BL-6298 measured this on 2026-12-03 at 97% memory load. At that load the runtime stops cooperative-blocking injection, so only the starvation check adds threads: 44 of 48 callers started in 30 s. With `System.Threading.ThreadPool.Blocking.IgnoreMemoryUsage` set, all 48 started in 0.02 s. Tests set that switch in `Curl.Engine.UnitTests.csproj`. Production does not, and programs that host `Libcurl` own their runtime config, so a switch in `Curl.Console` alone does not fix it.

Pick the fix: drive queued callbacks so a blocked caller never needs a pool thread (for example a dedicated thread, or making the caller path asynchronous end to end), or set the switch where Curl owns the host and document the limit for `Libcurl` hosts. Record the decision in Notes, marked "Decided by Claude under Stewart's delegation".

## Acceptance criteria

- [ ] A unit test shows the old behaviour fails at high memory load (or with the switch forced off) and the fix passes, with no wall-clock limit beyond a hang guard. Notes record both runs.
- [ ] The decision and its reach (`Curl.Console`, `Curl.Api`, `Libcurl` hosts) are recorded in Notes.
- [ ] `dotnet build` is clean, the Engine fast tests are green, and `Measure-CodeQuality.ps1 -Library Curl.Engine.UnitLibrary` shows 0 failing members.

## Notes

## Log

- 2026-12-03: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: dbdc7c0a 5a3a0b2e 0db37419.
