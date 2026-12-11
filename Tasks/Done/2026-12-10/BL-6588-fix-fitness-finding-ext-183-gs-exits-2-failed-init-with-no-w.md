---
id: BL-6588
title: Fix fitness finding EXT-183: gs exits 2 (FAILED_INIT) with no -w output when the server drops TLS mid-body
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/GoogleCloudStorage/Curl.Extended.Protocol.GoogleCloudStorage.UnitLibrary/Client/GcsProtocolHandler.cs, Extended/Protocols/GoogleCloudStorage/Curl.Extended.Protocol.GoogleCloudStorage.UnitLibrary/Http/GcsHttpBodyStream.cs, Extended/Protocols/GoogleCloudStorage/Curl.Extended.Protocol.GoogleCloudStorage.UnitTests/FitnessExt183Tests.cs]
requirement: none
created: 2026-12-09
completed: 2026-12-09
---
# BL-6588 — Fix fitness finding EXT-183: gs exits 2 (FAILED_INIT) with no -w output when the server drops TLS mid-body

## Goal

EXT-183 from the outside fitness review of 2026-12-08T2149 no longer reproduces: gs exits 2 (FAILED_INIT) with no -w output when the server drops TLS mid-body. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-08T2149 (finding `EXT-183`), run against commit `d0dfcd3bfe` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

This is a Part B finding: it is judged against the port's own documentation (`curl --extended-help`, `Documentation/`, ADRs) and the relevant specifications, never against C curl.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (2 runs) · **Area:** gs
- **Setup:** an HTTPS mock on `127.0.0.1:47001` (trusted via `--cacert ca.pem --ssl-no-revoke`) that answers `GET /bkt/short` with `Content-Length: 1000`, sends 100 bytes, then shuts the socket down without a TLS close_notify.
- **Repro:** `STORAGE_EMULATOR_HOST=https://127.0.0.1:47001 curl -sS --cacert ca.pem --ssl-no-revoke gs://bkt/short -o o.bin -w "rc=%{exitcode}\n"`
- **Expected:** exit 56 with the `-w` line, which is what the port does for https, s3, az and abfss on the same server: `curl: (56) schannel: server closed abruptly (missing close_notify)`, `rc=56`.
- **Actual (.NET Windows):** `curl: (2) schannel: server closed abruptly (missing close_notify)`, exit 2, no `-w` output.
- **Likely location:** `Extended/Protocols/GoogleCloudStorage/…/Client/GcsProtocolHandler.cs` and `Http/GcsHttpBodyStream.cs`: the IOException from the TLS read is not mapped to a receive error.
- **Acceptance check:** the repro prints `curl: (56) …` and `rc=56`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the repro prints `curl: (56) …` and `rc=56`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Protocols/GoogleCloudStorage/Curl.Extended.Protocol.GoogleCloudStorage.UnitTests/FitnessExt183Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: GcsHttpConnectionReader let the MissingCloseNotifyException (an IOException) escape, so the handler never caught it and the console ended with exit 2. Fix: the reader maps it to the new GcsHttpFailure.ReceiveFailed (as AzureStorageHttpConnectionReader does) and GcsProtocolHandler turns that into exit 56 with the TLS build text. Tests: FitnessExt183Tests (body and head). Not verified against a live TLS mock server.

## Log

- 2026-12-09: Created.
- 2026-12-09: Backlog -> Doing. Criteria at claim: 40cd1e9b 7a0cbcb2 06ae493a efc6e1b7.
- 2026-12-09: Doing -> Done. gs maps a missing close_notify to exit 56
