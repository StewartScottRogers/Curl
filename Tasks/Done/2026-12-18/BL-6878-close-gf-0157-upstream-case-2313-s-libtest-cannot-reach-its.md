---
id: BL-6878
title: Close GF-0157: Upstream case 2313's libtest cannot reach its in-memory socket pair under the gap run's case runner, so it dials ws://127.0.0.1:1/ and exits 7
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Conformance.UnitLibrary, Curl.Conformance.UnitTests]
requirement: none
created: 2026-12-18
completed: 2026-12-18
---
# BL-6878 — Close GF-0157: Upstream case 2313's libtest cannot reach its in-memory socket pair under the gap run's case runner, so it dials ws://127.0.0.1:1/ and exits 7

## Goal

Curl behaves as curl 8.24.0 does for every item of gap finding GF-0157 (Upstream case 2313's libtest cannot reach its in-memory socket pair under the gap run's case runner, so it dials ws://127.0.0.1:1/ and exits 7), so a later gap analysis measures each of `behaviour:test2313` as `match`.

## Context

- Finding: GF-0157, filed by the gap analysis office (ADR-0433).
- Area: behaviour. Severity: High. Introduced in: not stated upstream.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `behaviour:test2313`.
- Targeted curl version: 8.24.0 (Gap/Baselines/target.json).
- Yardstick: `tests/data/test*` in the curl 8.24.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

behaviour:test2313 (keywords ws, libtest; 'ws PONG queued while send buffer is blocked, oversized offset frame') expected 'upstream test2313 passes', actual '<verify><errorcode>: expected exit code 0, got 7', after 68 ms (work-windows/raw.json). Lib2313 (Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/Lib2313.cs) sets CURLOPT_URL ws://127.0.0.1:1/ and an open-socket callback that returns a LibTestSocketPairs number. The engine takes that number as the connection only when its EngineDialing carries SuppliedSockets (ADR-1652, BL-6866). Conformance/Harness/Curl.Conformance.UnitTests/UpstreamConformanceTests.cs:254 passes 'SuppliedSockets: invocation.SocketPairs'. Gap/Tools/Measure-UpstreamCases.cs:702 builds the same EngineDialing without it, so the engine dials port 1 and fails with CURLE_COULDNT_CONNECT. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- $env:LOCALAPPDATA/Curl/gap/upstream/8.24.0/tests/data $env:TEMP/raw.json 2313

Suggestion, copied from the finding:

No Curl product change is needed: Libcurl and Curl.Engine.UnitLibrary already take a supplied socket (BL-6866), and the case passes under Curl.Conformance.UnitTests. Stop the two case runners drifting apart. Move the EngineDialing the upstream case runner gives a libtest engine into one factory in Curl.Conformance.UnitLibrary, beside UpstreamCaseRunner and UpstreamCurlInvocation: InMemoryServerTcpDialer over the invocation's Connector, StalledLookupDnsResolver over LoopbackOnlyDnsResolver, the invocation's DatagramConnector and ConnectionListener, UsesHandBuiltNtlm true and SuppliedSockets invocation.SocketPairs. Make UpstreamConformanceTests use that factory. Then, on the gap branch (office work for an interactive session, not a factory lane), make Gap/Tools/Measure-UpstreamCases.cs line 702 call the factory, or at least pass SuppliedSockets: invocation.SocketPairs. Explained by ADR-1652: an open-socket callback's number stands for an in-memory connection only under an EngineDialing that supplies it.

## Acceptance criteria

- [x] `behaviour:test2313`: Curl answers what curl 8.24.0 answers, `upstream test2313 passes`, so the item measures `match`.
- [x] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [x] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

Root cause confirmed, and it is in Gap/ only. Gap/Tools/Measure-UpstreamCases.cs line 702 (MeasuredLibTests.CreateEngine, gap branch) builds its own EngineDialing without SuppliedSockets, so Lib2313's open-socket callback number is never mapped to the in-memory pair and the engine dials ws://127.0.0.1:1/ (exit 7). The product side is already right: UpstreamConformanceTests.cs:254 passes SuppliedSockets: invocation.SocketPairs and the case passes there. The gap tool builds the engine itself rather than calling any Curl.Conformance.UnitLibrary code, so a factory added there would still need the Gap/ file edited to be used; nothing on the product side can change what the gap run measures.

Exact change needed in Gap/Tools/Measure-UpstreamCases.cs line 702: append `, SuppliedSockets: invocation.SocketPairs` after `UsesHandBuiltNtlm: true` in the EngineDialing. Optional follow-up (product side, any lane): move that EngineDialing construction into one factory in Curl.Conformance.UnitLibrary beside UpstreamCaseRunner and have UpstreamConformanceTests use it, then have the gap tool call it.

- 2026-12-18 (interactive, Claude): fixed on the gap branch in 46ea6e736f: Measure-UpstreamCases.cs passes SuppliedSockets: invocation.SocketPairs, as UpstreamConformanceTests.cs:254 does. Measured with the fixed tool: 'dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- <8.24.0 tests/data> <out> 2313' printed 'Passed 1'. No product change, so no product build, test or gate change. GF-0157 closes on the next gap run once the fix reaches work/dark-factory through master.

## Log

- 2026-12-18: Created.
- 2026-12-18: Backlog -> Doing. lane-2 claim Criteria at claim: 7162819e 1fd5de8c 28346828.
- 2026-12-18: Doing -> Blocked. office fix needed in Gap/Tools: Measure-UpstreamCases.cs:702 must pass SuppliedSockets: invocation.SocketPairs; interactive session
- 2026-12-18: Blocked -> Doing. Criteria at claim: 7162819e 1fd5de8c 28346828.
- 2026-12-18: Doing -> Done. Fixed on the gap branch (46ea6e736f): the gap case runner passes SuppliedSockets; test2313 measured Passed 1. GF-0157 closes on the next gap run.
