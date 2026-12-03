---
id: BL-6241
title: Fix fitness finding EXT-134: gs:// downloads and uploads drop the URL query (?generation=N), so the live object is read or overwritten with exit 0
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Extended.Protocol.GoogleCloudStorage.UnitLibrary/Client/GcsProtocolHandler.cs, Curl.Extended.Protocol.GoogleCloudStorage.UnitLibrary/Signing/GcsRequestSigner.cs, Curl.Extended.Protocol.GoogleCloudStorage.UnitTests/GcsObjectGenerationQueryTests.cs]
requirement: none
created: 2026-12-02
completed: 2026-12-02
---
# BL-6241 — Fix fitness finding EXT-134: gs:// downloads and uploads drop the URL query (?generation=N), so the live object is read or overwritten with exit 0

## Goal

EXT-134 from the outside fitness review of 2026-12-02T1448 no longer reproduces: gs:// downloads and uploads drop the URL query (?generation=N), so the live object is read or overwritten with exit 0. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-02T1448, run against commit `12af970d99` (the `preview` release binaries, Windows x64 and Linux x64).

This is a Part B finding: it is judged against the port's own documentation (`curl --extended-help`, `Documentation/`, ADRs) and the relevant specifications, never against C curl.

The reviewer used Python mocks and real servers in Docker (pinned images named below); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium (silent wrong operation) · **Confidence:** Confirmed · **Area:** extended protocol gs, both platforms.
- **Mock server:** an HTTPS server on `127.0.0.1:47010` that logs request lines (any host is routed to it with `--connect-to ::127.0.0.1:47010`). `up.txt` is any small file.
- **Repro:**
  - `curl -sS -k --connect-to ::127.0.0.1:47010 --oauth2-bearer T "gs://bkt/obj?generation=1700000000000001" -o out.bin`
  - `curl -sS -k --connect-to ::127.0.0.1:47010 --oauth2-bearer T -T up.txt "gs://bkt/obj2?generation=5"`
- **Expected:** the query is sent (`GET /bkt/obj?generation=1700000000000001`, `PUT /bkt/obj2?generation=5`), as the port already does for s3 and az and for gs listings; with HMAC signing, the canonical query includes it.
- **Actual (.NET):** `GET /bkt/obj` and `PUT /bkt/obj2`, exit 0.
- **Likely location:** `Curl.Extended.Protocol.GoogleCloudStorage.UnitLibrary/Client/GcsProtocolHandler.cs`, `TransferAsync`: only `ListAsync` passes `GcsEndpoint.QueryOf`; pass it for object transfers too, and to `GcsRequestSigner`.
- **Acceptance check:** the mock logs `GET /bkt/obj?generation=1700000000000001` and `PUT /bkt/obj2?generation=5`.

The `touches` above are the review's "Likely location" files (checked to exist) plus the new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the mock logs `GET /bkt/obj?generation=1700000000000001` and `PUT /bkt/obj2?generation=5`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Curl.Extended.Protocol.GoogleCloudStorage.UnitTests/GcsObjectGenerationQueryTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

GcsProtocolHandler.TransferAsync now passes GcsEndpoint.QueryOf(url query) to GcsOperations.DownloadAsync and UploadAsync, which hand it to GcsClient.ExchangeAsync; the client already encodes it into the target and into GcsRequestSigner's canonical query, so the signer needed no change. Verified: 6 new tests in GcsObjectGenerationQueryTests (GET ?generation=1700000000000001, PUT ?generation=5, multiple parameters, none, HMAC signature differs with the query on GET and PUT); GoogleCloudStorage.UnitTests 180 passed; whole-solution dotnet build 0 warnings 0 errors.

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: bca98a3a 96060eaa 06ae493a efc6e1b7.
- 2026-12-02: Doing -> Done. gs:// object downloads and uploads send and sign the URL query; verified by 6 new unit tests and a clean build
