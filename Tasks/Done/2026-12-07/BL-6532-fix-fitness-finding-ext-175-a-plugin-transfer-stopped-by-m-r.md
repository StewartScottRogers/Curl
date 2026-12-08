---
id: BL-6532
title: Fix fitness finding EXT-175: a plugin transfer stopped by `-m` reports 0 bytes after writing gigabytes
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Plugin/Curl.Extended.Protocol.Plugin.UnitLibrary/HelperProtocolHandler.cs, Extended/Protocols/Plugin/Curl.Extended.Protocol.Plugin.UnitLibrary/HelperExchange.cs, Extended/Protocols/Plugin/Curl.Extended.Protocol.Plugin.UnitTests/FitnessExt175Tests.cs]
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6532 — Fix fitness finding EXT-175: a plugin transfer stopped by `-m` reports 0 bytes after writing gigabytes

## Goal

EXT-175 from the outside fitness review of 2026-12-07T0124 no longer reproduces: a plugin transfer stopped by `-m` reports 0 bytes after writing gigabytes. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `EXT-175`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

This is a Part B finding: it is judged against Curl's own documentation, ADRs, help text and the protocol specifications, never against C curl (root `CLAUDE.md`, "Extensions").

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (3 runs) · **Area:** plugin protocol
- **Setup:** a helper `curl-proto-demo` on `PATH` that writes `x` to standard output without end.
- **Repro:** `curl-port -sS -m 5 demo://host/x -o out.bin -w "[%{exitcode}] size_download=%{size_download}\n"`
- **Expected:** exit 28 with a byte count matching what was written, as for every other protocol.
- **Actual:** `curl: (28) Operation timed out after 5006 milliseconds with 0 bytes received` and `size_download=0`, while `out.bin` held 197,121 bytes in one run and about 8.9 GB and 10.9 GB in two others.
- **Likely location:** the plugin handler's progress reporting in `Extended/Protocols/Plugin/…` (no progress call per chunk copied from the helper).
- **Acceptance check:** the byte count in the message and `%{size_download}` equal the size of `out.bin`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the byte count in the message and `%{size_download}` equal the size of `out.bin`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Protocols/Plugin/Curl.Extended.Protocol.Plugin.UnitTests/FitnessExt175Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Cause: HelperExchange.CopyBodyAsync wrote each chunk to the output but never called context.Progress.ReportDownloaded, and the -m watchdog (MaxTimeWatchdog) and %{size_download} read the byte count from progress reports, so a cancelled plugin transfer showed 0 bytes.
Fix: one ReportDownloaded(total, null) per chunk after the write. Tests: FitnessExt175Tests (cancel mid-body: output length equals reported bytes; running total on success). Measured: plugin UnitTests 79 pass, solution builds with -warnaserror, Measure-CodeQuality -Library Curl.Extended.Protocol.Plugin.UnitLibrary lists 0 failing members.
End to end (Windows, curl.exe Debug build, a .cmd helper looping echo, -m 3): exit 28, "with 142956 bytes received", size_download=142956, out.bin 142956 bytes. Whole-solution fast tests (--no-build): no failing project.

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 17602310 f7034818 06ae493a efc6e1b7.
- 2026-12-07: Doing -> Done. Plugin body copy reports progress per chunk; verified end to end
