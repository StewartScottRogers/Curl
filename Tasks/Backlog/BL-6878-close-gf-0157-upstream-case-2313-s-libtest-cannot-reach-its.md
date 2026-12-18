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
completed:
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

- [ ] `behaviour:test2313`: Curl answers what curl 8.24.0 answers, `upstream test2313 passes`, so the item measures `match`.
- [ ] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [ ] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

## Log

- 2026-12-18: Created.
