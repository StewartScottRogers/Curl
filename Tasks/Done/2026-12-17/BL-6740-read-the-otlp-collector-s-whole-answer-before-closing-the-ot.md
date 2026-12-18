---
id: BL-6740
title: Read the OTLP collector's whole answer before closing the --otel-endpoint connection
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Extended/Features/OpenTelemetry/Curl.Extension.OpenTelemetry.UnitLibrary/Otlp/OtlpHttpExporter.cs, Extended/Features/OpenTelemetry/Curl.Extension.OpenTelemetry.UnitTests/Otlp/OtlpHttpExporterTests.cs]
requirement: none
created: 2026-12-13
completed: 2026-12-14
---
# BL-6740 — Read the OTLP collector's whole answer before closing the --otel-endpoint connection

## Goal

With `--otel-endpoint`, Curl reads the collector's whole answer before it closes the connection, so the collector's write of its answer never fails.

## Context

Reported by the Surly book's CI on 2026-12-13 against v0.4.0-preview.22: `Z:\repos\Surly\Documentation\Bug-Reports\2026-12-13T2231-Curl-bug-report.md` holds the reproduction and a control. The reporter measured it on Windows, 5 runs of 5; the cause below was confirmed by reading the code at bc6e023b21, not by a rerun.

`OtlpHttpExporter.ExportAsync` returns the outcome of `ReadStatusLineAsync` inside `await using (connection)`. `ReadStatusLineAsync` stops at the first line feed, so the connection is disposed with the headers and body unread. A collector that sends its body a moment after its head gets a connection reset. An ordinary `-d` POST to the same collector waits for the body.

No span is lost: the collector has the whole request by then.

## Acceptance criteria

- [x] A test in `OtlpHttpExporterTests` shows that the exporter reads every byte of an answer whose body arrives after its status line before it disposes the connection, for a `Content-Length` answer, a chunked answer and one ended by the close of the connection.
- [x] A test shows that the exporter stops at the end of a `Content-Length` or chunked body on a connection the collector keeps open, without waiting for the close.
- [x] A test shows that a read that fails after a 2xx status still counts as a successful export.
- [x] A test shows that an answer longer than the exporter's size limit ends the read and keeps the outcome its status gave.
- [x] Cancelling the export's token while the rest of the answer is read ends the read; a test pins it.
- [x] `Curl.Extension.OpenTelemetry.UnitLibrary` stays inside the four quality gates, and the fast tests pass.

## Notes

- The request already says `Connection: close`, but a collector may ignore it, so the close of the connection cannot be the only end of the body.
- Check whether a shared reader for HTTP answers exists in `Curl.Extension.Abstractions` or the other exporters of `Extended/Features` before writing one.
## Log

- 2026-12-13: Created.
- 2026-12-13: Backlog -> Doing. Criteria at claim: 41b81c77 0759b46c 7f500d44 e783c951 00072f1e db646be0.
- 2026-12-14: Doing -> Done. PR #494 merged at d09bf6070e; tagged v0.4.0-preview.24. A collector that delays its body is reset 5 of 5 by the old build and 0 of 5 by the new one. ADR-1638.
