---
id: GF-0157
title: Upstream case 2313's libtest cannot reach its in-memory socket pair under the gap run's case runner, so it dials ws://127.0.0.1:1/ and exits 7
area: behaviour
platform: windows
key: behaviour:gap-case-runner-engine-lacks-supplied-socket-pairs
severity: High
status: closed
scope: target
introduced-in:
opened: 2026-12-18_1134
closed: 2026-12-18_2049
regression: false
items: [behaviour:test2313]
touches: [Curl.Conformance.UnitLibrary, Curl.Conformance.UnitTests]
task: BL-6878
tasks: [BL-6878]
---
# GF-0157 - Upstream case 2313's libtest cannot reach its in-memory socket pair under the gap run's case runner, so it dials ws://127.0.0.1:1/ and exits 7

## Summary

Curl differs from upstream curl in behaviour: Upstream case 2313's libtest cannot reach its in-memory socket pair under the gap run's case runner, so it dials ws://127.0.0.1:1/ and exits 7.

## Evidence

behaviour:test2313 (keywords ws, libtest; 'ws PONG queued while send buffer is blocked, oversized offset frame') expected 'upstream test2313 passes', actual '<verify><errorcode>: expected exit code 0, got 7', after 68 ms (work-windows/raw.json). Lib2313 (Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/Lib2313.cs) sets CURLOPT_URL ws://127.0.0.1:1/ and an open-socket callback that returns a LibTestSocketPairs number. The engine takes that number as the connection only when its EngineDialing carries SuppliedSockets (ADR-1652, BL-6866). Conformance/Harness/Curl.Conformance.UnitTests/UpstreamConformanceTests.cs:254 passes 'SuppliedSockets: invocation.SocketPairs'. Gap/Tools/Measure-UpstreamCases.cs:702 builds the same EngineDialing without it, so the engine dials port 1 and fails with CURLE_COULDNT_CONNECT. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- $env:LOCALAPPDATA/Curl/gap/upstream/8.24.0/tests/data $env:TEMP/raw.json 2313

## Suggestion

No Curl product change is needed: Libcurl and Curl.Engine.UnitLibrary already take a supplied socket (BL-6866), and the case passes under Curl.Conformance.UnitTests. Stop the two case runners drifting apart. Move the EngineDialing the upstream case runner gives a libtest engine into one factory in Curl.Conformance.UnitLibrary, beside UpstreamCaseRunner and UpstreamCurlInvocation: InMemoryServerTcpDialer over the invocation's Connector, StalledLookupDnsResolver over LoopbackOnlyDnsResolver, the invocation's DatagramConnector and ConnectionListener, UsesHandBuiltNtlm true and SuppliedSockets invocation.SocketPairs. Make UpstreamConformanceTests use that factory. Then, on the gap branch (office work for an interactive session, not a factory lane), make Gap/Tools/Measure-UpstreamCases.cs line 702 call the factory, or at least pass SuppliedSockets: invocation.SocketPairs. Explained by ADR-1652: an open-socket callback's number stands for an in-memory connection only under an EngineDialing that supplies it.

## Measurements

- 2026-12-18_1134: 1 of 1 items are gaps.
- 2026-12-18_2049: 0 of 1 items are gaps.
- 2026-12-28_2044: 0 of 1 items are gaps.
- 2026-12-31_0906: 0 of 1 items are gaps.

## Log

- 2026-12-18_1134: Opened by gap-behaviour.
- 2026-12-18_1441: Filed BL-6878.
- 2026-12-18_2049: Closed: run 2026-12-18_2049 measured every item as match or excluded on windows.
