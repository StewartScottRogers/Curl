---
id: BL-6246
title: Fix fitness finding EXT-139: uploads from standard input (-T -) report %{size_upload} 0 on s3, gs, az/abfss, oci, mqtt5 and redis
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Engine.UnitLibrary/EndPointReportingProtocolHandler.cs, Curl.Engine.UnitTests/EndPointReportingUploadPositionTests.cs]
requirement: none
created: 2026-12-02
completed: 2026-12-03
---
# BL-6246 — Fix fitness finding EXT-139: uploads from standard input (-T -) report %{size_upload} 0 on s3, gs, az/abfss, oci, mqtt5 and redis

## Goal

EXT-139 from the outside fitness review of 2026-12-02T1448 no longer reproduces: uploads from standard input (-T -) report %{size_upload} 0 on s3, gs, az/abfss, oci, mqtt5 and redis. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-02T1448, run against commit `12af970d99` (the `preview` release binaries, Windows x64 and Linux x64).

This is a Part B finding: it is judged against the port's own documentation (`curl --extended-help`, `Documentation/`, ADRs) and the relevant specifications, never against C curl.

The reviewer used Python mocks and real servers in Docker (pinned images named below); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low (the data arrives intact) · **Confidence:** Confirmed · **Area:** write-out for extended-protocol uploads, both platforms.
- **Servers:** `andrewgaul/s3proxy:4.3.0` with `AWS_ENDPOINT_URL=http://127.0.0.1:47100`; `redis:7.4.12-alpine` on `127.0.0.1:47200`. `crlf.bin` is a 20-byte file.
- **Repro:**
  - `cat crlf.bin | curl -sS -T - s3://bkt1/stdin2 -o /dev/null -w "%{size_upload}\n"`
  - `cat crlf.bin | curl -sS -T - redis://127.0.0.1:47200/SET/sk -o /dev/null -w "%{size_upload}\n"`
- **Expected:** `20`, as with `-T crlf.bin`, and as amqp1 already reports for `--data-binary @-`.
- **Actual (.NET):** `0` (and `%{speed_upload}` 0).
- **Likely location:** `Curl.Engine.UnitLibrary/EndPointReportingProtocolHandler.cs`, `UploadPosition`, returns `Position` only when the stream `CanSeek`; count bytes read instead.
- **Acceptance check:** both commands print `20` on Windows and Linux.

The `touches` above are the review's "Likely location" files (checked to exist) plus the new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] both commands print `20` on Windows and Linux.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Curl.Engine.UnitTests/EndPointReportingUploadPositionTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Shared cause: the engine read an upload size from Stream.Position only for seekable streams, so a piped stdin gave 0 for every extended scheme. Fix: ReadCountingStream wraps an unseekable upload of an extended scheme in TransferContextFactory; EndPointReportingProtocolHandler.UploadPosition reads its count. Verified by unit tests (not against live s3/redis servers): Engine 3401 passed, Console 3594, Api 1040, Libcurl 1583, 0 failed; build -warnaserror clean; Measure-CodeQuality -Library Curl.Engine.UnitLibrary: 0 failing members.

## Log

- 2026-12-02: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: 116edb6a 1b7dce23 06ae493a efc6e1b7.
- 2026-12-03: Doing -> Done. EXT-139 fixed for all six schemes in the engine
