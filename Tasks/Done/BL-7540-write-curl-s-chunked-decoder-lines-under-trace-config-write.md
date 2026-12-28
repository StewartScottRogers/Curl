---
id: BL-7540
title: Write curl's chunked decoder lines under --trace-config write
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitLibrary/ClientWriterTraceEvents.cs]
requirement: none
created: 2026-12-28
completed: 2026-12-28
---
# BL-7540 — Write curl's chunked decoder lines under --trace-config write

## Goal

--trace-config write prints curl 8.24.0's chunked-decoder lines for a chunked response, and traces the decoded bytes as the body.

## Context

Seen in BL-7523: for a chunked response curl writes `[WRITE] looking for transfer decoder: chunked`, `added transfer decoder` and `http_chunked` lines; Curl writes none and traces the raw chunk bytes (16) where curl's body line is the decoded 6. Start at `Transfer/Engine/Curl.Engine.UnitLibrary/ClientWriterTraceEvents.cs`; measure with `--trace-config read,write -v` on a loopback server.

## Acceptance criteria

- [x] A unit test pins the [WRITE] lines of a chunked response as curl 8.24.0 writes them.
- [x] Changed libraries stay inside the four quality gates.

## Notes

- `ChunkedBodyWriteTrace` writes curl 8.24.0's decoder lines; `--raw` and `--no-http-transfer-decoding` trace the raw bytes as body.
- curl 8.24.0's `-v` and `--trace-ascii` data lines show the chunk framing too (`{ [16 bytes data]`), so Curl's data lines were already right; only the `[WRITE]` lines were missing.
- Also changed, outside `touches`: `ManagedEasyTransfer.SetUp.cs` and `CurlCommandRunner.TransferEvents.cs` (pass whether the body is raw).

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 4e999220 aa16e487.
- 2026-12-28: Doing -> Done. CI run 52322454290 passed
