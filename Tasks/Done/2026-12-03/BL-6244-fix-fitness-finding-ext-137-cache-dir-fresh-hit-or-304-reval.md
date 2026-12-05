---
id: BL-6244
title: Fix fitness finding EXT-137: --cache-dir (fresh hit or 304 revalidation) and --replay write the header block twice to -D
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Extension.HttpCache.UnitLibrary/StoredResponseOutput.cs, Curl.Extension.RecordReplay.UnitLibrary/RecordReplayTransferHook.cs, Curl.Extension.HttpCache.UnitTests/StoredResponseOutputDumpHeaderTests.cs, Curl.Extension.RecordReplay.UnitTests/RecordReplayDumpHeaderTests.cs]
requirement: none
created: 2026-12-02
completed: 2026-12-02
---
# BL-6244 — Fix fitness finding EXT-137: --cache-dir (fresh hit or 304 revalidation) and --replay write the header block twice to -D

## Goal

EXT-137 from the outside fitness review of 2026-12-02T1448 no longer reproduces: --cache-dir (fresh hit or 304 revalidation) and --replay write the header block twice to -D. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-02T1448, run against commit `12af970d99` (the `preview` release binaries, Windows x64 and Linux x64).

This is a Part B finding: it is judged against the port's own documentation (`curl --extended-help`, `Documentation/`, ADRs) and the relevant specifications, never against C curl.

The reviewer used Python mocks and real servers in Docker (pinned images named below); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium (wrong output file) · **Confidence:** Confirmed (Windows 5 runs, Linux 2) · **Area:** extension options `--cache-dir` and `--record` / `--replay`, both platforms.
- **Mock server:** `127.0.0.1:48001`: `/cache?...&cc=max-age=0&etag=e1` answers 200 with `Cache-Control: max-age=0` and `ETag: "e1"`, and 304 when `If-None-Match: "e1"` is sent; `/x` answers 200 `ok`.
- **Repro:**
  - `U="http://127.0.0.1:48001/cache?t=6&cc=max-age=0&etag=e1"; curl -sS --cache-dir cd3 "$U" -o /dev/null; curl -sS --cache-dir cd3 "$U" -D h1.txt -o /dev/null; grep -c "^HTTP" h1.txt`
  - `curl -sS --record rr1 http://127.0.0.1:48001/x -o /dev/null; curl -sS --replay rr1 http://127.0.0.1:48001/x -D r1.txt -o /dev/null; grep -c "^HTTP" r1.txt`
- **Expected (ADR-1069, ADR-1135):** one header block per response: both `grep -c` print `1`. A fresh hit (`cc=max-age=60`) also writes one block.
- **Actual (.NET):** both print `2` (also with `-D -`). With `-i -D h2 -o o2`, `o2` has one block and `h2` two.
- **Likely location:** `Curl.Extension.HttpCache.UnitLibrary/StoredResponseOutput.cs` (lines 17–18) and `Curl.Extension.RecordReplay.UnitLibrary/RecordReplayTransferHook.cs` (~lines 80/84) write to both `HeaderOutput` and `DumpHeaderOutput`, but `TransferContextFactory.HeaderOutputOf` (`Curl.Engine.UnitLibrary`) already makes `HeaderOutput` the `-D` stream or a tee. Check `DeltaDownload` / `CapturedResponse.WriteHeadersAsync` too.
- **Acceptance check:** both `grep -c` commands print `1`; with `-i -D h -o o`, each file has one block.

The `touches` above are the review's "Likely location" files (checked to exist) plus the new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] both `grep -c` commands print `1`; with `-i -D h -o o`, each file has one block.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Curl.Extension.HttpCache.UnitTests/StoredResponseOutputDumpHeaderTests.cs`, `Curl.Extension.RecordReplay.UnitTests/RecordReplayDumpHeaderTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: e9f5a58a 9c0b4bb8 06ae493a efc6e1b7.
- 2026-12-02: Doing -> Done. Fixed: cache hits, 304 revalidation and --replay write the head once to -D; tests added
