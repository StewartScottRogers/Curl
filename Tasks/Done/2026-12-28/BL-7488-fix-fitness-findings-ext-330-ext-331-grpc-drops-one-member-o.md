---
id: BL-7488
title: Fix fitness findings EXT-330, EXT-331: grpc drops one member of a oneof and cannot import well-known types
priority: Medium
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Grpc/Curl.Extended.Protocol.Grpc.UnitLibrary, Wire/Protobuf/Curl.Protobuf.UnitLibrary]
requirement: none
created: 2026-12-27
completed: 2026-12-27
---
# BL-7488 — Fix fitness findings EXT-330, EXT-331: grpc drops one member of a oneof and cannot import well-known types

## Goal

EXT-330, EXT-331 from the outside fitness review of 2026-12-27T1135 no longer reproduce: Curl behaves as each acceptance check states.

## Context

From the outside fitness review of 2026-12-27T1135 (https://github.com/StewartScottRogers/Surly/blob/5925683054e5d7a06298bad8788d767ca3562360/DockerServerTests/reports/Curl-Fitness-Review-2026-12-27T1135.md), run against commit `0de3079344` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Stewart asked for its findings to be filed and worked, as Surly's message of 2026-12-27 says. STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Schannel-only text was judged against Windows' own curl 8.23.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Conformance/Known-Upstream-Curl-Defects.md` instead (ADR-1611). EXT- findings are judged against their specification, not against curl.

Check first that it still reproduces on the current branch, which has fixes the reviewed build lacks. `P` and `U` stand for a free local port and a server's URL. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit. Test only against servers on this computer.

The findings, verbatim:

### EXT-330 [Low] (new): --grpc-proto cannot read a .proto that imports a google/protobuf well-known type

- Confidence: Confirmed (Windows)
- Protocol/area: grpc --grpc-proto
- Repro: q.proto: `syntax="proto3"; package p; import "google/protobuf/timestamp.proto"; message M{google.protobuf.Timestamp t=1;} service S{rpc U(M) returns(M);}` then `curl --grpc-proto q.proto -d '{}' grpc://127.0.0.1:P/p.S/U`. Same for empty, wrappers, duration, struct, field_mask, any.
- Expected: resolved, as protoc and grpcurl do from their built-in copies (the port already implements their JSON forms, ADR-1228, ADR-1232).
- Actual: `curl: (26) --grpc-proto: q.proto:1:29: Import "google/protobuf/timestamp.proto" was not found.` Workaround that works: supply a copy of the file under q.proto's folder.
- Likely location: the .proto loader in Curl.Extended.Protocol.Grpc (files read only from the proto's directory).
- Acceptance check: the repro sends the request with no extra file.

### EXT-331 [Low] (new): grpc -d naming two members of one oneof silently drops one

- Confidence: Confirmed (Windows, twice)
- Protocol/area: grpc request JSON
- Repro: o.proto `syntax="proto3"; message M{oneof o{string a=1; int32 b=2;}} service S{rpc U(M) returns(M);}`; echo server; `curl --grpc-proto o.proto -d '{"a":"x","b":1}' grpc://127.0.0.1:P/S/U`
- Expected: exit 2, as for other invalid -d JSON; proto3 JSON parsers reject two members of a oneof.
- Actual: exit 0; only `"b": 1` is sent, `a` is lost.
- Likely location: protobuf JSON reader (ADR-1120).
- Acceptance check: exit 2 and nothing sent.

The `touches` above are the review's likely source files, or the nearest match where it named none; widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-330's acceptance check holds on the platforms it names.
- [x] EXT-331's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

The ten `google/protobuf` well-known type files are declared in `WellKnownProtoFiles` and used when the reader has no file of that path (`descriptor.proto` is not among them). A second field of one oneof in JSON is `OneofAlreadySet`, exit 2. Published build: the EXT-330 repro reads the .proto and connects with no extra file; the EXT-331 repro exits 2 before connecting.

Full gates: GitHub run 52217934477 passed.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 8e8e40ab 036f9867 1f86c427 722cb6df c271975f 5b435bc9.
- 2026-12-27: Doing -> Done. CI run 52222367028 passed
