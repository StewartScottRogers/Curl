---
id: BL-6258
title: Close GF-0105: An ipfs:// or ipns:// path's %2F is decoded, so '..' segments climb out of the gateway path
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Core.UnitLibrary, Curl.Core.UnitTests]
requirement: none
created: 2026-12-02
completed: 2026-12-02
---
# BL-6258 — Close GF-0105: An ipfs:// or ipns:// path's %2F is decoded, so '..' segments climb out of the gateway path

## Goal

Curl behaves as curl 8.23.0 does for every item of gap finding GF-0105 (An ipfs:// or ipns:// path's %2F is decoded, so '..' segments climb out of the gateway path), so a later gap analysis measures each of `behaviour:test1691`, `behaviour:test1692` as `match`.

## Context

- Finding: GF-0105, filed by the gap analysis office (ADR-0433).
- Area: behaviour. Severity: High. Introduced in: not stated upstream.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `behaviour:test1691`, `behaviour:test1692`.
- Targeted curl version: 8.23.0 (Gap/Baselines/target.json).
- Yardstick: `tests/data/test*` in the curl 8.23.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

test1691: <verify><protocol> differs at byte 5 (line 1): expected "GET /private/gateway/ipfs/bafybeidecnvkrygux6uoukouzps5ofkeevoqland7kopseiod6pzqvjg7u/%2F..%2F..%2F..%2F..%2F..%2Fadmin/config HTTP/1.1", got "GET /admin/config HTTP/1.1". test1692 (ipns) is the same. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- <release>/tests/data $env:TEMP/raw.json 1691

Suggestion, copied from the finding:

In Curl.Core.UnitLibrary/IpfsGatewayRewriter.cs (TryBuildPath, PercentDecode, TryPercentEncodePath), keep an encoded slash in the input path encoded: re-encode a decoded '/' from the ipfs/ipns path as uppercase %2F, as curl 8.23.0 does. The dot segments then stay literal and the request stays under the gateway's /ipfs/<cid>/ prefix. Add unit tests for both schemes.

## Acceptance criteria

- [x] `behaviour:test1691`: Curl answers what curl 8.23.0 answers, `reference curl exits 0; stdout 0 bytes: `, so the item measures `match`.
- [x] `behaviour:test1692`: Curl answers what curl 8.23.0 answers, `reference curl exits 0; stdout 0 bytes: `, so the item measures `match`.
- [x] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [x] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

Quality: Measure-CodeQuality.ps1 -Library Curl.Core.UnitLibrary: 100% line, 100% branch, 0 failing members. Core.UnitTests 2077 passed, Console.UnitTests 3592 passed.

Fix in IpfsGatewayRewriter: a slash decoded from %2F is kept as %2F in the gateway path (marker value in the decoded list), so dot segments stay literal under /ipfs/<cid>/. Expected request line taken from the finding evidence (GET /private/gateway/ipfs/<cid>/%2F..%2F...%2Fadmin/config). Unit tests added for ipfs and ipns; two older expectations (c%2Fd, the printable-byte sweep) changed to match. The two behaviour items are ticked on the unit evidence; only a later gap run can mark them match. No option changed, so --ai-help is untouched.

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: aa695877 4e84b3c5 1fd5de8c 28346828.
- 2026-12-02: Doing -> Done. Fixed; the two behaviour items close on a later gap run
