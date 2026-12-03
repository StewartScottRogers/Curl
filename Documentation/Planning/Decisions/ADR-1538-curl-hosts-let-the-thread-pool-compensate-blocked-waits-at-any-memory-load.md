# ADR-1538: Curl's hosts let the thread pool add threads for blocked waits at any memory load

- Status: Accepted
- Date: 2026-12-03
- Decided by Claude under Stewart's delegation (BL-6299).

## Context

A transfer driven through a multi handle runs on thread-pool threads. Each callback it asks for is queued in
`MultiCallbackQueue` for the application's next `curl_multi_perform`, and the transfer's thread waits on a task until
that perform has run it (BL-6294). The portable .NET thread pool adds a thread at once for a pool thread blocked on a
task (cooperative blocking), but only while the GC's memory load is below its high-memory threshold. Above it, threads
come only from the starvation check, about one every half second or slower, so a multi-driven transfer can stall.
BL-6298 measured this at 97% memory load: 44 of 48 blocked callers started in 30 s without the switch, and all 48 in
0.02 s with it.

Two fixes were considered:

1. Have the engine raise `ThreadPool.SetMinThreads` by one for each blocked pool-thread caller. This was rejected. It
   changes a process-wide setting in every program that hosts `Libcurl` or `Curl.Api`. It was also unreliable in the
   test host: while the runtime already counts a thread blocked in a task wait, the raised minimum did not start the
   remaining callers, and the 30 s hang guard expired in 2 of 6 runs at 99% memory load.
2. Set the runtime switch `System.Threading.ThreadPool.Blocking.IgnoreMemoryUsage` in the hosts Curl owns.

## Decision

- `Curl.Console` (the `curl` executable) and `Curl.Mcp` (`curl-mcp`, which runs curl in process) set
  `System.Threading.ThreadPool.Blocking.IgnoreMemoryUsage=true` as a `RuntimeHostConfigurationOption`. It lands in
  each host's `.runtimeconfig.json`, and `HostRuntimeConfigTests` in `Curl.Console.UnitTests` and
  `Curl.Mcp.UnitTests` pin it there.
- Native AOT passes every `RuntimeHostConfigurationOption` to the compiler as `--runtimeknob`, so the published binary
  carries the switch and `AppContext` reads it with no `.runtimeconfig.json`. A native-AOT probe published with the same
  item printed `IgnoreMemoryUsage=true`.
- On Windows the SDK publishes native AOT with `System.Threading.ThreadPool.UseWindowsThreadPool=true`, so the AOT
  `curl.exe` there uses the Windows thread pool, which this switch does not affect. In the AOT probe, 48 callers blocked
  on a task started within 23-190 ms on that pool, with or without the switch. On Linux and macOS, AOT uses the portable
  pool, and the switch takes effect.
- Programs that host `Libcurl` or `Curl.Api` own their runtime configuration, and the engine does not change it. Both
  READMEs tell them to set the switch in their project file.
- `Curl.Engine.UnitTests` keeps the switch it set in BL-6298, so its test process matches the hosts.

## Consequences

- `curl` and `curl-mcp` no longer depend on the machine's memory load to start a thread for a blocked multi callback.
- A `Libcurl` or `Curl.Api` program that leaves the switch out can still stall at high memory load. That is documented,
  not prevented.
- A host Curl adds later that drives a multi handle sets the same switch and pins it with a test.
