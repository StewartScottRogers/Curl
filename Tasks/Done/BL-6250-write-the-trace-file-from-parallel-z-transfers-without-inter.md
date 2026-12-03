---
id: BL-6250
title: Write the --trace file from parallel -Z transfers without interleaving or a crash with exit 2
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Console/TraceFileOpenedOnFirstWriteStream.cs, Curl.Output.UnitLibrary/TraceTransferEventWriter.cs, Curl.Console.UnitTests/TraceFileParallelWriteTests.cs]
requirement: none
created: 2026-12-02
completed: 2026-12-02
---
# BL-6250 — Write the --trace file from parallel -Z transfers without interleaving or a crash with exit 2

## Goal

Parallel `-Z` transfers that share one `--trace` / `--trace-ascii` file write whole, ordered lines,
and never crash the run.

## Context

The BL-6234 lane saw this once on 2026-12-02, before its fix. It ran a 30-URL `-Z` HTTP/2 download
with `--trace-ascii <file> --trace-config ids` against the STD-274 lighttpd server. The run ended
with `curl: (2) Specified argument was out of the range of valid values.`, exit 2. The trace file
had lines from different transfers mixed together, and stretches of NUL bytes.

An `ArgumentOutOfRangeException` from a stream write, together with NUL padding, is the mark of
unsynchronised concurrent writes to one `FileStream` or buffer: two writers move the position at
the same time. The writers are `Curl.Console/TraceFileOpenedOnFirstWriteStream.cs` and
`Curl.Output.UnitLibrary/TraceTransferEventWriter.cs`.

curl writes trace output from a single thread, so its lines are never interleaved within a line.
Lines from different transfers alternate, each prefixed with its ids.

It did not happen again after BL-6234's fix. Reproduce it with a unit test that drives many
writers at once, rather than relying on that server.

## Acceptance criteria

- [x] `TraceFileParallelWriteTests` drives at least 16 concurrent transfers' trace writes into one trace stream, and shows that every line is whole, the file has no NUL bytes, and no exception is thrown.
- [x] The trace writer serialises writes, through a lock or a single writer queue, without changing the bytes a single transfer writes. The existing trace tests still pass.
- [x] `dotnet build` is clean, and `dotnet test --filter "TestCategory!=Integration"` is green for `Curl.Console.UnitTests` and `Curl.Output.UnitTests`.

## Notes

Cause confirmed: `TraceFileOpenedOnFirstWriteStream` locked only the open, so every `Write` and `Flush` ran unsynchronised on the shared file stream. `TraceTransferEventWriter` already builds each event as one buffer and does one `Write`, so it needed no change; the fix is the lock in the stream (Write, Flush and the close now hold the one gate). New `TraceFileParallelWriteTests` (16 concurrent writers, 300 events each, over a shared stream backed by a MemoryStream) failed before the fix with NUL bytes in the file and passes after. Built the whole solution (0 warnings); fast tests: Curl.Console.UnitTests 3592 passed, 41 skipped, 0 failed; Curl.Output.UnitTests 920 passed, 4 skipped, 0 failed.

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: 74b20e8c e1dd3b64 27ddf02c.
- 2026-12-02: Doing -> Done. Trace file writes serialised; parallel test added
